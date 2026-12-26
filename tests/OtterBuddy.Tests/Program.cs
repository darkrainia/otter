// Bewusst ohne Test-Framework: `dotnet run --project tests/OtterBuddy.Tests`
using OtterBuddy.Core;
using OtterBuddy.Core.Sync;

if (args is ["--serve", var port, var web]) { DevServer.Run(int.Parse(port), web); return 0; }

if (args is ["--peer", var peerHost, var peerDir, ..]) return await Peer.Run(peerHost, peerDir, args[3..]);

int ok = 0, bad = 0;
void Eq<T>(T got, T want, string what)
{
    if (EqualityComparer<T>.Default.Equals(got, want)) { ok++; return; }
    bad++; Console.WriteLine($"FEHLER {what}: erwartet <{want}>, bekam <{got}>");
}

var now = new DateTime(2026, 12, 26, 14, 30, 0); // Samstag
DateTime D(int m, int d, int h, int min = 0, int y = 2026) => new(y, m, d, h, min, 0);
const QuickKind Todo = QuickKind.Todo, Rem = QuickKind.Reminder, Ap = QuickKind.Appointment;
void Q(string s, QuickKind k, string text, DateTime? due = null, Repeat r = Repeat.None, bool time = true, double? hours = null)
{
    var e = QuickParser.Parse(s, now);
    Eq((e.Kind, e.Text, e.Due, e.Repeat, e.HasTime, e.Length?.TotalHours), (k, text, due, r, due is not null && time, hours), s);
}

Q("Milch kaufen", Todo, "Milch kaufen");
Q("3 Äpfel kaufen", Todo, "3 Äpfel kaufen");
Q("heute aufräumen", Todo, "heute aufräumen");
Q("Bericht für Montag", Todo, "Bericht für Montag");
Q("Version 1.2 testen", Todo, "Version 1.2 testen");
Q("31.02. Unsinn", Todo, "31.02. Unsinn");
Q("in 20 min Tee", Rem, "Tee", now.AddMinutes(20));
Q("Wäsche in 2 Stunden", Rem, "Wäsche", now.AddHours(2));
Q("um 18:30 Müll rausbringen", Rem, "Müll rausbringen", D(12, 26, 18, 30));
Q("um 18.30 Uhr Müll", Rem, "Müll", D(12, 26, 18, 30));
Q("Müll rausbringen um 9", Rem, "Müll rausbringen", D(12, 27, 9));
Q("um 18:30", Rem, "um 18:30", D(12, 26, 18, 30));
Q("täglich um 9 Medis", Rem, "Medis", D(12, 27, 9), Repeat.Daily);
Q("werktags 7:00 Aufstehen", Rem, "Aufstehen", D(12, 28, 7), Repeat.Weekdays);
Q("Erinnerung: morgen 9 Uhr Oma anrufen", Rem, "Oma anrufen", D(12, 27, 9));
Q("am 31.12 um 16 uhr essen bei Mama", Ap, "essen bei Mama", D(12, 31, 16));
Q("Essen bei Mama am 31.12. um 16 Uhr", Ap, "Essen bei Mama", D(12, 31, 16));
Q("31.12 um 16 Uhr Essen", Ap, "Essen", D(12, 31, 16));
Q("31.12 16:30 Essen", Ap, "Essen", D(12, 31, 16, 30));
Q("31.12. 20 Uhr Party", Ap, "Party", D(12, 31, 20));
Q("am 03.01. Rechnung", Ap, "Rechnung", D(1, 3, 9, 0, 2027), time: false);
Q("am 5.6.2027 Hochzeit", Ap, "Hochzeit", D(6, 5, 9, 0, 2027), time: false);
Q("nächsten Samstag Flohmarkt", Ap, "Flohmarkt", D(1, 2, 9, 0, 2027), time: false);
Q("nächsten Samstag 10 Uhr Flohmarkt", Ap, "Flohmarkt", D(1, 2, 10, 0, 2027));
Q("nächsten Samstag 20 Uhr Kino", Ap, "Kino", D(1, 2, 20, 0, 2027));
Q("Samstag 20 Uhr Kino", Ap, "Kino", D(12, 26, 20));
Q("am Montag Bericht", Ap, "Bericht", D(12, 28, 9), time: false);
Q("Samstag 10:00 Markt", Ap, "Markt", D(1, 2, 10, 0, 2027));
Q("morgen 9 Uhr Zahnarzt", Ap, "Zahnarzt", D(12, 27, 9));
Q("morgen Oma besuchen", Ap, "Oma besuchen", D(12, 27, 9), time: false);
Q("übermorgen um 8 Sport", Ap, "Sport", D(12, 28, 8));
Q("jeden Montag 8 Uhr Meeting", Ap, "Meeting", D(12, 28, 8), Repeat.Weekly);
Q("morgen von 16 bis 18 Uhr Kino", Ap, "Kino", D(12, 27, 16), hours: 2);
Q("Freitag 14:30-16:00 Workshop", Ap, "Workshop", D(1, 1, 14, 30, 2027), hours: 1.5);
Q("Freitag 22 bis 2 Uhr Party", Ap, "Party", D(1, 1, 22, 0, 2027), hours: 4);
Q("Termin: um 18 Uhr Friseur", Ap, "Friseur", D(12, 26, 18));
var all = QuickParser.Parse("nächsten Samstag Flohmarkt", now).ToAppointment(60);
Eq((all.AllDay, all.Start, all.End), (true, D(1, 2, 0, 0, 2027), D(1, 2, 0, 0, 2027)), "ohne Uhrzeit ganztägig");

var dir = Directory.CreateTempSubdirectory().FullName;
var file = Path.Combine(dir, "x", "daten.json");
var st = new Store(file, () => now);
st.AddTodo(" Übung "); st.SetTodo(st.Data.Todos[0], true);
st.AddReminder("Täglich", now.AddDays(-3), Repeat.Daily);
st.AddReminder("Einmal", now.AddMinutes(-1), Repeat.None);
st.AddReminder("Später", now.AddMinutes(1), Repeat.None);
Eq(st.DueReminders().Count(), 2, "fällige");
st.Snooze(st.Data.Reminders[1], 5);
Eq(st.DueReminders().Count(), 1, "geschlummert");
st.CompleteReminder(st.Data.Reminders[0]);
Eq(st.Data.Reminders[0].Due, now.AddDays(1), "nächster Termin liegt in der Zukunft");
st.CompleteReminder(st.Data.Reminders[1]);
Eq(st.Data.Reminders.Count, 2, "einmalige verschwindet");
Eq(Store.Next(D(12, 25, 8), Repeat.Weekdays), D(12, 28, 8), "Freitag -> Montag");
var st2 = new Store(file, () => now);
Eq(st2.Data.Todos[0].Text, "Übung", "neu geladen"); Eq(st2.Data.Todos[0].Done, true, "erledigt gespeichert");
Eq(st2.Data.Reminders[0].Repeat, Repeat.Daily, "Wiederholung gespeichert");
File.WriteAllText(file, "{kaputt");
var st3 = new Store(file, () => now);
Eq(st3.Data.Todos.Count, 0, "defekte Datei"); Eq(File.Exists(st3.RecoveredFrom), true, "defekte Datei gesichert");

var p = new Pomodoro(st3, () => now);
var fin = new List<Phase>(); p.Finished += fin.Add;
void Run(double minutes) { for (var i = 0; i < minutes * 6; i++) { now = now.AddSeconds(10); p.Tick(); } }
p.StartWork(); Run(24); Eq(p.Phase, Phase.Work, "arbeitet"); Run(1); Eq(p.Phase, Phase.ShortBreak, "Pause");
Eq(st3.BlocksOn(now), 1, "Block gezählt"); Run(5); Eq(p.Phase, Phase.Idle, "wartet auf Klick");
p.StartWork(); Run(10); p.TogglePause(); Run(60); Eq(p.Left, TimeSpan.FromMinutes(15), "pausiert"); p.TogglePause();
p.Suspend(true); Run(30); p.TogglePause(); p.Suspend(false); Run(3); Eq(p.Left, TimeSpan.FromMinutes(15), "Pause überlebt Nicht stören"); p.TogglePause();
now = now.AddHours(8); p.Tick(); Eq(p.Phase, Phase.Work, "Standby zählt nicht"); Eq(p.Left, TimeSpan.FromMinutes(15), "Standby Restzeit");
Run(15); Run(5); p.StartWork(); Run(30); p.StartWork(); Run(25); Eq(p.Phase, Phase.LongBreak, "lange Pause nach 4");
Eq(p.Total, TimeSpan.FromMinutes(15), "Länge lange Pause");
p.StartWork(); p.Skip(); Eq(p.Phase, Phase.ShortBreak, "übersprungen"); Eq(st3.Data.Blocks.Values.Sum(), 4, "Skip zählt nicht");
Eq(fin.Count(x => x == Phase.Work), 4, "Meldungen");

// ---- Kalender
now = new DateTime(2026, 12, 26, 14, 30, 0);
int N(Appointment a, DateTime f, DateTime t) => CalendarMath.Between(a, f, t).Count();
Appointment A(DateTime s, double hours, Series r = Series.None, int? lead = 60, bool all = false) => new() { Title = "T", Start = s, End = s.AddHours(hours), Series = r, LeadMinutes = lead, AllDay = all };
var year = (D(1, 1, 0, 0, 2027), D(12, 31, 0, 0, 2027));
Eq(N(A(D(12, 26, 15), 1), D(12, 26, 0), D(12, 26, 0)), 1, "Termin heute");
Eq(N(A(D(12, 25, 22), 4), D(12, 26, 0), D(12, 26, 0)), 1, "über Mitternacht");
Eq(N(A(D(12, 25, 22), 2), D(12, 26, 0), D(12, 26, 0)), 0, "endet um Mitternacht");
Eq(N(A(D(12, 24, 0), 48, all: true), D(12, 26, 0), D(12, 26, 0)), 1, "ganztägig, letzter Tag");
Eq(N(A(D(12, 24, 0), 48, all: true), D(12, 27, 0), D(12, 27, 0)), 0, "ganztägig, danach");
Eq(N(A(D(1, 5, 9, 0, 2021), 1, Series.Weekly), year.Item1, year.Item2), 52, "wöchentlich");
Eq(N(A(D(1, 31, 9, 0, 2021), 1, Series.Monthly), year.Item1, year.Item2), 12, "monatlich am 31.");
Eq(CalendarMath.Between(A(D(1, 31, 9, 0, 2021), 1, Series.Monthly), D(2, 1, 0, 0, 2027), D(2, 28, 0, 0, 2027)).Single().Start, D(2, 28, 9, 0, 2027), "31. im Februar");
Eq(CalendarMath.Between(A(D(1, 31, 9, 0, 2021), 1, Series.Monthly), D(3, 1, 0, 0, 2027), D(3, 31, 0, 0, 2027)).Single().Start, D(3, 31, 9, 0, 2027), "danach wieder der 31.");
Eq(N(A(D(2, 29, 9, 0, 1996), 1, Series.Yearly), year.Item1, year.Item2), 1, "Geburtstag 29.02.");
Eq(N(A(D(6, 1, 9, 0, 2028), 1, Series.Yearly), year.Item1, year.Item2), 0, "Serie beginnt später");

var cf = Path.Combine(dir, "kal.json");
var cs = new Store(cf, () => now);
var a1 = A(D(12, 26, 16), 1); cs.SaveAppointment(a1);
Eq(cs.DueAppointment(), null, "noch nicht"); now = D(12, 26, 15);
Eq(cs.DueAppointment()?.Start, D(12, 26, 16), "eine Stunde vorher");
cs.SnoozeAppointment(a1, D(12, 26, 16)); Eq(cs.DueAppointment(), null, "bis zum Beginn"); now = D(12, 26, 16);
Eq(cs.DueAppointment() is not null, true, "zum Beginn"); cs.ConfirmAppointment(cs.DueAppointment()!); Eq(cs.DueAppointment(), null, "bestätigt");
var a2 = A(D(12, 26, 16, 20), 1); cs.SaveAppointment(a2); Eq(cs.DueAppointment(), null, "Vorlauf verstrichen: nicht sofort");
now = D(12, 26, 16, 20); Eq(cs.DueAppointment()?.Item, a2, "sondern zum Beginn"); now = D(12, 26, 18); Eq(cs.DueAppointment(), null, "vorbei klingelt nicht nach");
var a3 = A(D(12, 28, 9), 1, Series.Weekly, 1440); cs.SaveAppointment(a3); now = D(12, 27, 10);
Eq(cs.DueAppointment()?.Start, D(12, 28, 9), "1 Tag vorher"); cs.ConfirmAppointment(cs.DueAppointment()!); now = D(1, 3, 10, 0, 2027);
Eq(cs.DueAppointment()?.Start, D(1, 4, 9, 0, 2027), "nächste Woche wieder"); cs.SkipOccurrence(cs.DueAppointment()!);
Eq(cs.DueAppointment(), null, "einzeln gelöscht"); Eq(cs.AppointmentsOn(D(1, 11, 0, 0, 2027)).Count, 1, "Serie bleibt");
now = D(1, 9, 8, 0, 2027); var a4 = A(D(1, 9, 0, 0, 2027), 0, lead: 0, all: true); cs.SaveAppointment(a4); Eq(cs.DueAppointment(), null, "ganztägig vor 9");
now = D(1, 9, 9, 0, 2027); Eq(cs.DueAppointment()?.Item, a4, "ganztägig um 9");
var cs2 = new Store(cf, () => now); Eq(cs2.Data.Appointments.Count, 4, "Termine gespeichert"); Eq(cs2.Data.Appointments[2].Skipped.Count, 1, "Ausnahmen gespeichert");
Eq(new Store(file, () => now).Settings.DefaultLeadMinutes, 60, "Vorgabe auch bei alten Daten");

// ---- Abgleich
now = new DateTime(2026, 12, 26, 14, 30, 0);
var pair = Pairing.Create("otter-test-1");
Eq(Pairing.Parse(pair.Code)?.Vault, pair.Vault, "Code hin und zurück"); Eq(Pairing.Parse("otter1:x:y"), null, "falscher Code");
Eq(Pairing.Parse(pair.Code[..^1]), null, "abgeschnittener Code");
var sealedText = pair.Seal("id1", "Zahnarzt ♥");
Eq(pair.Open("id1", sealedText), "Zahnarzt ♥", "entschlüsselt"); Eq(pair.Open("id2", sealedText), null, "vertauschtes Dokument");
Eq(Pairing.Create("otter-test-1").Open("id1", sealedText), null, "fremder Schlüssel");

IRemote cloud = new FakeCloud();
var useFirestore = Array.IndexOf(args, "--firestore") is >= 0 and var fi ? args[fi + 1] : null;
if (useFirestore is not null)
{
    using var h = new HttpClient();
    await h.PutAsync($"{useFirestore}/emulator/v1/projects/{pair.Project}:securityRules", new StringContent(
        System.Text.Json.JsonSerializer.Serialize(new { rules = new { files = new[] { new { name = "security.rules", content = pair.Rules } } } })));
    cloud = new Firestore(pair.Project, pair.Vault, new HttpClient(), useFirestore);
    try { await new Firestore(pair.Project, "fremd", new HttpClient(), useFirestore).Pull(null, default); Eq(true, false, "fremder Ort gesperrt"); }
    catch (SyncException e) { Eq(e.Problem, SyncProblem.Rules, "fremder Ort gesperrt"); }
}
(Store S, SyncEngine E) Device(string name)
{
    var s = new Store(Path.Combine(dir, name, "daten.json"), () => now);
    return (s, new SyncEngine(s, Path.Combine(dir, name, "sync.json"), _ => cloud, null, () => now));
}
async Task Both(params SyncEngine[] es) { foreach (var e in es) { Eq(await e.Sync(), true, "Abgleich " + e.Error?.Message); } }
var (pc, pcE) = Device("pc"); var (ph, phE) = Device("ph");
pc.AddTodo("Milch"); pc.AddReminder("Tee", now.AddMinutes(5), Repeat.None); pc.AddBlock(); pc.AddBlock(); ph.AddTodo("Brot");
pcE.Pair(pair); phE.Pair(Pairing.Parse(pair.Code)!);
await Both(pcE, phE, pcE);
string Todos(Store s) => string.Join(",", s.Data.Todos.OrderBy(t => t.Text).Select(t => t.Text + (t.Done ? "+" : "")));
Eq(Todos(pc), "Brot,Milch", "PC hat beides"); Eq(Todos(ph), "Brot,Milch", "Handy hat beides"); Eq(ph.BlocksOn(now), 2, "Blöcke vom PC");
ph.AddBlock(); await Both(phE, pcE); Eq((pc.BlocksOn(now), ph.BlocksOn(now)), (3, 3), "Blöcke addiert");
Eq(pcE.Collect() || phE.Collect(), false, "kein Ping-Pong");

now = now.AddMinutes(5); Eq((pc.Alerts().Count, ph.Alerts().Count), (1, 1), "beide klingeln");
ph.CompleteReminder(ph.Alerts()[0].Reminder!); await Both(phE, pcE); Eq(pc.Alerts().Count, 0, "am Handy bestätigt, am PC weg");
var ap = A(now.AddHours(3), 1); pc.SaveAppointment(ap); await Both(pcE, phE); Eq(ph.NextAlertAt(), now.AddHours(2), "Handy stellt Wecker");
now = now.AddHours(2); Eq((pc.Alerts().Count, ph.Alerts().Count), (1, 1), "Termin klingelt auf beiden"); pc.ConfirmAppointment(pc.Alerts()[0].Occurrence!);
await Both(pcE, phE); Eq((ph.Alerts().Count, ph.NextAlertAt()), (0, (DateTime?)null), "Termin am PC bestätigt");

Todo M(Store s) => s.Data.Todos.Single(t => t.Text.StartsWith("Milch"));
var keep = M(pc); M(pc).Text = "Milch PC"; pc.Save(); pcE.Collect(); now = now.AddSeconds(5); M(ph).Text = "Milch Handy"; ph.Save(); phE.Collect(); now = now.AddSeconds(5);
await Both(phE, pcE, phE); Eq((M(pc).Text, M(ph).Text), ("Milch Handy", "Milch Handy"), "spätere Änderung gewinnt"); Eq(ReferenceEquals(keep, M(pc)), true, "Objekt bleibt erhalten");
M(ph).Text = "Milch 1"; ph.Save(); phE.Collect(); now = now.AddSeconds(5); M(pc).Text = "Milch 2"; pc.Save(); pcE.Collect();
await Both(phE, pcE, phE); Eq((M(pc).Text, M(ph).Text), ("Milch 2", "Milch 2"), "auch wenn die frühere zuerst ankommt");
pc.RemoveTodo(M(pc)); await Both(pcE, phE); Eq(Todos(ph), "Brot", "gelöscht"); await Both(phE, pcE); Eq(Todos(pc), "Brot", "bleibt gelöscht");

ph.AddTodo("offline"); (ph, phE) = Device("ph"); await Both(phE, pcE); Eq(Todos(pc), "Brot,offline", "Neustart vergisst nichts");
File.WriteAllText(Path.Combine(dir, "ph", "daten.json"), "{kaputt"); (ph, phE) = Device("ph");
await Both(phE, pcE); Eq((Todos(ph), Todos(pc)), ("Brot,offline", "Brot,offline"), "Datenverlust löscht nichts, sondern lädt neu"); Eq(ph.BlocksOn(now), 3, "auch die Blöcke");
for (var i = 0; i < 650; i++) pc.Data.Todos.Add(new Todo { Text = "x" + i, Created = now }); pc.Save();
await Both(pcE, phE); Eq(ph.Data.Todos.Count, 652, "viele auf einmal");
await Task.WhenAll(Enumerable.Range(0, 6).Select(async i => { if (i % 2 == 0) await pcE.Sync(); else await phE.Sync(); })); Eq(Todos(pc) == Todos(ph), true, "gleichzeitig");
phE.Unpair(); Eq((phE.Paired, ph.Data.Todos.Count), (false, 652), "Trennen behält die Daten");

// ---- Handy-Schnittstelle
now = new DateTime(2026, 12, 26, 14, 30, 0);
var (ms, me) = Device("api"); var mp = new Pomodoro(ms, () => now, true); var api = new OtterBuddy.Core.Mobile.MobileApi(ms, mp, me, () => now);
System.Text.Json.Nodes.JsonNode Call(string m, object? a = null) => System.Text.Json.Nodes.JsonNode.Parse(api.Call(m, a is null ? "" : System.Text.Json.JsonSerializer.Serialize(a)))!;
Eq((string?)Call("quickPreview", new { text = "am 31.12 um 16 uhr essen bei Mama" })["label"], "Kalender „essen bei Mama“: Donnerstag, 31. Dezember, 16:00–17:00", "Vorschau"); Eq(ms.Data.Appointments.Count, 0, "Vorschau trägt nichts ein");
Call("quickAdd", new { text = "am 31.12 um 16 uhr essen bei Mama" }); Eq(ms.Data.Appointments.Count, 1, "eingetragen");
Eq((string?)Call("reminderSave", new { text = "x", due = "2026-12-26T10:00", repeat = 0 })["error"], "Dieser Zeitpunkt ist schon vorbei.", "vergangen abgelehnt");
Call("reminderSave", new { text = "x", due = "2026-12-26T10:00", repeat = 1 }); Eq(ms.Data.Reminders[0].Due, D(12, 27, 10), "täglich ab morgen");
Eq((string?)Call("appointmentSave", new { title = "U", start = "2026-12-28T09:00", end = "2027-01-05T09:00", allDay = true, series = 1, lead = 60 })["error"], "Der Termin ist länger als sein Wiederholungsabstand.", "zu lange Serie");
Eq(((System.Text.Json.Nodes.JsonArray)Call("range", new { from = "2026-12-28T00:00", to = "2027-01-03T00:00" })["items"]!).Count, 1, "Monatsansicht");
Call("pomodoro", new { @do = "start" }); var snap = mp.Snapshot(); now = now.AddMinutes(25);
var mp2 = new Pomodoro(ms, () => now, true); mp2.Restore(snap); mp2.Tick(); Eq((mp2.Phase, ms.BlocksOn(now)), (Phase.ShortBreak, 1), "Pomodoro überlebt App-Ende");
Eq(Call("state")["error"], null, "Zustand"); Eq((string?)Call("pair", new { code = "quatsch" })["error"], "Das ist kein Code vom Otter am PC.", "falscher QR-Code");

Console.WriteLine($"{ok} ok, {bad} fehlgeschlagen");
return bad == 0 ? 0 : 1;

/// <summary>Verhält sich wie Firestore, nur im Speicher.</summary>
sealed class FakeCloud : IRemote
{
    readonly Dictionary<string, (string Blob, long Rev)> _docs = [];
    long _clock;
    public Task<(List<RemoteDoc> Docs, string? Cursor)> Pull(string? cursor, CancellationToken ct)
    {
        var from = cursor is null ? 0 : long.Parse(cursor);
        var l = _docs.Where(d => d.Value.Rev > from).OrderBy(d => d.Value.Rev).Select(d => new RemoteDoc(d.Key, d.Value.Blob, d.Value.Rev.ToString())).ToList();
        return Task.FromResult((l, l.Count > 0 ? l[^1].Rev : cursor));
    }
    public Task<bool> Push(IReadOnlyList<RemoteDoc> docs, CancellationToken ct)
    {
        if (docs.Any(d => (_docs.TryGetValue(d.Id, out var o) ? o.Rev.ToString() : null) != d.Rev)) return Task.FromResult(false);
        foreach (var d in docs) _docs[d.Id] = (d.Blob, ++_clock);
        return Task.FromResult(true);
    }
}

/// <summary>Zeigt die Handy-Oberfläche im normalen Browser: dotnet run -- --serve 8080 src/OtterBuddy.Mobile/Assets/web</summary>
static class DevServer
{
    public static void Run(int port, string web)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var store = new Store(Path.Combine(dir, "daten.json"));
        var pomodoro = new Pomodoro(store, null, true);
        var api = new OtterBuddy.Core.Mobile.MobileApi(store, pomodoro, new SyncEngine(store, Path.Combine(dir, "sync.json"), _ => new FakeCloud()));
        using var l = new System.Net.HttpListener();
        l.Prefixes.Add($"http://localhost:{port}/");
        l.Start();
        while (true)
        {
            var c = l.GetContext();
            var path = c.Request.Url!.AbsolutePath;
            byte[] data;
            if (path == "/call")
            {
                var body = new StreamReader(c.Request.InputStream).ReadToEnd();
                pomodoro.Tick();
                data = System.Text.Encoding.UTF8.GetBytes(api.Call(c.Request.QueryString["m"]!, body));
            }
            else
            {
                var f = Path.Combine(web, path == "/" ? "index.html" : Path.GetFileName(path));
                if (!File.Exists(f)) { c.Response.StatusCode = 404; c.Response.Close(); continue; }
                c.Response.ContentType = Path.GetExtension(f) switch { ".html" => "text/html; charset=utf-8", ".js" => "text/javascript; charset=utf-8", ".css" => "text/css; charset=utf-8", _ => "image/png" };
                data = File.ReadAllBytes(f);
            }
            c.Response.OutputStream.Write(data);
            c.Response.Close();
        }
    }
}

/// <summary>Spielt im Android-Test den PC: --peer HOST ORDNER [code | add TEXT | list]</summary>
static class Peer
{
    public static async Task<int> Run(string host, string dir, string[] a)
    {
        var store = new Store(Path.Combine(dir, "daten.json"));
        var sync = new SyncEngine(store, Path.Combine(dir, "sync.json"), p => new Firestore(p.Project, p.Vault, new HttpClient(), host));
        if (a[0] == "code")
        {
            var p = Pairing.Create("demo-otter");
            using var h = new HttpClient();
            (await h.PutAsync($"{host}/emulator/v1/projects/{p.Project}:securityRules", new StringContent(System.Text.Json.JsonSerializer.Serialize(
                new { rules = new { files = new[] { new { name = "security.rules", content = p.Rules } } } })))).EnsureSuccessStatusCode();
            sync.Pair(p);
            Console.WriteLine(p.Code);
        }
        if (a[0] == "add") store.AddTodo(a[1]);
        if (!await sync.Sync()) { Console.Error.WriteLine(sync.Error?.Message); return 1; }
        if (a[0] == "list")
        {
            foreach (var t in store.Data.Todos) Console.WriteLine($"todo {t.Text} {t.Done}");
            foreach (var r in store.Data.Reminders) Console.WriteLine($"erinnerung {r.Text}");
        }
        return 0;
    }
}
