using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OtterBuddy.Core.Sync;

/// <summary>
/// Hält zwei Geräte gleich. Statt jede Änderung mitzuschreiben, vergleicht es den Bestand mit dem zuletzt
/// abgeglichenen Stand. Haben beide Seiten denselben Eintrag geändert, gewinnt die spätere Änderung.
/// </summary>
public sealed class SyncEngine
{
    sealed class Shadow { public string Hash { get; set; } = ""; public string? Rev { get; set; } }

    sealed class State
    {
        public string? Code { get; set; }
        public string Device { get; set; } = Guid.NewGuid().ToString("N")[..8];
        public string? Cursor { get; set; }
        public DateTime LastFull { get; set; }
        public Dictionary<string, Shadow> Items { get; set; } = [];
        public Dictionary<string, long> Dirty { get; set; } = [];
    }

    readonly Store _store;
    readonly string _file;
    readonly Func<DateTime> _now;
    readonly Func<Pairing, IRemote> _connect;
    readonly Action<Action> _guard;
    readonly SemaphoreSlim _busy = new(1, 1);
    readonly State _s;
    IRemote? _remote;

    public Pairing? Pairing { get; private set; }
    public bool Paired => Pairing is not null;
    public DateTime? LastOk { get; private set; }
    public SyncException? Error { get; private set; }
    public event Action? StatusChanged;

    /// <param name="guard">Führt Zugriffe auf den Store aus, z. B. unter einer Sperre.</param>
    public SyncEngine(Store store, string file, Func<Pairing, IRemote> connect, Action<Action>? guard = null, Func<DateTime>? now = null)
    {
        (_store, _file, _connect) = (store, file, connect);
        _guard = guard ?? (a => a());
        _now = now ?? (() => DateTime.Now);
        try { _s = File.Exists(file) ? JsonSerializer.Deserialize<State>(File.ReadAllText(file)) ?? new() : new(); }
        catch (JsonException) { _s = new(); }
        // Leerer Bestand nach Datenverlust heißt nicht „alles gelöscht“: dann neu herunterladen.
        if (store.StartedEmpty) Forget();
        Pairing = Pairing.Parse(_s.Code);
        store.OwnBlocksKey = _s.Device;
    }

    void Forget() { _s.Items.Clear(); _s.Dirty.Clear(); _s.Cursor = null; }

    public void Pair(Pairing p)
    {
        _guard(() =>
        {
            Forget();
            (_s.Code, Pairing, _remote, LastOk, Error) = (p.Code, p, null, null, null);
            Write();
        });
        StatusChanged?.Invoke();
    }

    public void Unpair()
    {
        _guard(() =>
        {
            Forget();
            (_s.Code, Pairing, _remote, LastOk, Error) = (null, null, null, null, null);
            Write();
        });
        StatusChanged?.Invoke();
    }

    void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(_s));
            File.Move(_file + ".tmp", _file, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // nächster Abgleich holt es nach
    }

    static string Hash(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..24];

    /// <summary>Merkt sich, was hier seit dem letzten Abgleich geändert wurde.</summary>
    /// <returns>Gibt es etwas hochzuladen?</returns>
    public bool Collect()
    {
        if (!Paired) return false;
        var ms = new DateTimeOffset(_now()).ToUnixTimeMilliseconds();
        var before = _s.Dirty.Count;
        var current = _store.Export();
        foreach (var (key, json) in current)
        {
            var same = _s.Items.TryGetValue(key, out var sh) && sh.Hash == Hash(json);
            if (same) _s.Dirty.Remove(key);
            else if (_s.Dirty.TryGetValue(key, out _) && _last.TryGetValue(key, out var l) && l == json) { }
            else _s.Dirty[key] = ms;
            _last[key] = json;
        }
        foreach (var (key, sh) in _s.Items)
            if (sh.Hash != "" && !current.ContainsKey(key) && !key.StartsWith("b:")) _s.Dirty.TryAdd(key, ms);
        if (_s.Dirty.Count != before) Write();
        return _s.Dirty.Count > 0;
    }
    readonly Dictionary<string, string> _last = [];

    /// <summary>Ein kompletter Abgleich. Fehler landen in <see cref="Error"/>.</summary>
    public async Task<bool> Sync(CancellationToken ct = default)
    {
        if (Pairing is not { } p) return false;
        await _busy.WaitAsync(ct);
        try
        {
            var remote = _remote ??= _connect(p);
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var full = false;
                string? from = null;
                _guard(() =>
                {
                    Collect();
                    full = _s.Cursor is null || _now() - _s.LastFull > TimeSpan.FromDays(1);
                    from = full ? null : _s.Cursor;
                });
                var (docs, cursor) = await remote.Pull(from, ct);
                List<(string Key, string Hash, RemoteDoc Doc)> push = [];
                var same = true;
                _guard(() =>
                {
                    if (!(same = Pairing == p)) return;      // inzwischen getrennt oder neu gekoppelt
                    Collect();
                    Apply(p, docs);
                    if (full) _s.LastFull = _now();
                    _s.Cursor = from = cursor;
                    push = Outgoing(p);
                    Write();
                });
                if (!same) return false;
                if (push.Count == 0) { Done(null); return true; }
                var ok = true;
                foreach (var part in push.Chunk(200))
                {
                    if (!await remote.Push(part.Select(x => x.Doc).ToList(), ct)) { ok = false; break; }
                    _guard(() =>
                    {
                        if (!(same = Pairing == p)) return;
                        foreach (var x in part)
                        {
                            // Den neuen Stand liefert der nächste Abruf; bis dahin gilt der Inhalt als abgeglichen.
                            _s.Items[x.Key] = new Shadow { Hash = x.Hash, Rev = x.Doc.Rev };
                            _s.Dirty.Remove(x.Key);
                        }
                        Write();
                    });
                    if (!same) return false;
                }
                if (!ok) continue;                    // anderes Gerät war schneller: neu holen, neu entscheiden
                (docs, cursor) = await remote.Pull(from, ct);
                _guard(() =>
                {
                    if (!(same = Pairing == p)) return;
                    Collect();
                    Apply(p, docs);
                    _s.Cursor = cursor;
                    Write();
                });
                if (!same) return false;
                Done(null);
                return true;
            }
            throw new SyncException(SyncProblem.Other, "Beide Geräte schreiben gerade gleichzeitig. Ich versuche es gleich nochmal.");
        }
        catch (SyncException e) { Done(e); return false; }
        finally { _busy.Release(); }
    }

    void Done(SyncException? e)
    {
        Error = e;
        if (e is null) LastOk = _now();
        StatusChanged?.Invoke();
    }

    List<(string, string, RemoteDoc)> Outgoing(Pairing p)
    {
        Collect();
        var current = _store.Export();
        var list = new List<(string, string, RemoteDoc)>();
        foreach (var (key, ms) in _s.Dirty)
        {
            var id = p.DocId(key);
            var json = current.GetValueOrDefault(key);
            var body = new JsonObject { ["k"] = key, ["m"] = ms, ["j"] = json }.ToJsonString();
            list.Add((key, json is null ? "" : Hash(json), new RemoteDoc(id, p.Seal(id, body), _s.Items.GetValueOrDefault(key)?.Rev)));
        }
        return list;
    }

    void Apply(Pairing p, List<RemoteDoc> docs)
    {
        var current = _store.Export();
        var changes = new List<(string Key, string? Json, string? Rev)>();
        foreach (var d in docs)
        {
            if (p.Open(d.Id, d.Blob) is not { } plain) continue;       // fremd oder beschädigt
            var body = JsonNode.Parse(plain)!;
            var key = (string)body["k"]!;
            var json = (string?)body["j"];
            if (p.DocId(key) != d.Id) continue;
            var mine = current.GetValueOrDefault(key);
            if (_s.Dirty.TryGetValue(key, out var ms) && mine != json && ms > (long)body["m"]!)
            {
                // Hier wurde später geändert: behalten, aber auf dem neuen Stand aufsetzen.
                (_s.Items.TryGetValue(key, out var sh) ? sh : _s.Items[key] = new Shadow()).Rev = d.Rev;
                continue;
            }
            changes.Add((key, json, d.Rev));
        }
        if (changes.Count == 0) return;
        _store.Import(changes.Where(c => c.Json != current.GetValueOrDefault(c.Key)).Select(c => (c.Key, c.Json)).ToList());
        var after = _store.Export();
        foreach (var (key, json, rev) in changes)
        {
            var now = after.GetValueOrDefault(key);
            _s.Items[key] = new Shadow { Hash = now is null ? json is null ? "" : Hash(json) : Hash(now), Rev = rev };
            _s.Dirty.Remove(key);
            if (now is not null) _last[key] = now;
        }
    }
}
