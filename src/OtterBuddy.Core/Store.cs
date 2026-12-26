using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OtterBuddy.Core;

/// <summary>Hält alle Daten und schreibt jede Änderung sofort in eine lokale JSON-Datei.</summary>
public sealed class Store
{
    const int MaxLog = 200;
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    readonly string _file;
    readonly Func<DateTime> _now;

    public AppData Data { get; }
    public Settings Settings => Data.Settings;
    /// <summary>Gesetzt, wenn die Datendatei unlesbar war und beiseitegelegt wurde.</summary>
    public string? RecoveredFrom { get; private set; }
    /// <summary>Es gab beim Start keine (lesbaren) Daten.</summary>
    public bool StartedEmpty { get; private set; }
    public string? SaveError { get; private set; }
    public event Action? Changed;

    public Store(string file, Func<DateTime>? now = null)
    {
        _file = file;
        _now = now ?? (() => DateTime.Now);
        Data = Load();
    }

    AppData Load()
    {
        if (!File.Exists(_file)) { StartedEmpty = true; return new AppData(); }
        try
        {
            var d = JsonSerializer.Deserialize<AppData>(File.ReadAllText(_file), Json) ?? new AppData();
            d.Settings ??= new(); d.Reminders ??= []; d.Todos ??= []; d.Appointments ??= []; d.Log ??= []; d.Blocks ??= []; d.OtherBlocks ??= [];
            return d;
        }
        catch (JsonException)
        {
            StartedEmpty = true;
            RecoveredFrom = _file + $".defekt-{_now():yyyyMMdd-HHmmss}";
            File.Move(_file, RecoveredFrom, true);
            return new AppData();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var tmp = _file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Data, Json));
            File.Move(tmp, _file, true);
            SaveError = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SaveError = e.Message;
        }
        Changed?.Invoke();
    }

    public void Log(string kind, string text)
    {
        Data.Log.Insert(0, new LogEntry { At = _now(), Kind = kind, Text = text });
        if (Data.Log.Count > MaxLog) Data.Log.RemoveRange(MaxLog, Data.Log.Count - MaxLog);
    }

    // ---- Abgleich mit anderen Geräten
    /// <summary>Kennung dieses Geräts für die Pomodoro-Blöcke, die je Gerät gezählt werden.</summary>
    public string OwnBlocksKey { get; set; } = "";
    static readonly JsonSerializerOptions Compact = new(Json) { WriteIndented = false };

    /// <summary>Alle abgleichbaren Einträge als Schlüssel und JSON.</summary>
    public Dictionary<string, string> Export()
    {
        var d = new Dictionary<string, string>();
        foreach (var r in Data.Reminders) d[$"r:{r.Id}"] = JsonSerializer.Serialize(r, Compact);
        foreach (var t in Data.Todos) d[$"t:{t.Id}"] = JsonSerializer.Serialize(t, Compact);
        foreach (var a in Data.Appointments) d[$"a:{a.Id}"] = JsonSerializer.Serialize(a, Compact);
        foreach (var (day, n) in Data.Blocks) d[$"b:{day}:{OwnBlocksKey}"] = n.ToString();
        foreach (var (key, n) in Data.OtherBlocks) d[$"b:{key}"] = n.ToString();
        return d;
    }

    /// <summary>Übernimmt Einträge eines anderen Geräts; json = null löscht.</summary>
    public void Import(IReadOnlyList<(string Key, string? Json)> items)
    {
        if (items.Count == 0) return;
        foreach (var (key, json) in items)
        {
            var id = key[2..];
            switch (key[0])
            {
                case 'r': Merge(Data.Reminders, x => x.Id.ToString() == id, json); break;
                case 't': Merge(Data.Todos, x => x.Id.ToString() == id, json); break;
                case 'a': Merge(Data.Appointments, x => x.Id.ToString() == id, json); break;
                case 'b' when json is not null && int.TryParse(json, out var n):
                    if (OwnBlocksKey.Length > 0 && id.EndsWith(":" + OwnBlocksKey)) Data.Blocks[id[..10]] = Math.Max(n, Data.Blocks.GetValueOrDefault(id[..10]));
                    else Data.OtherBlocks[id] = n;
                    break;
            }
        }
        Save();
    }

    static void Merge<T>(List<T> list, Predicate<T> match, string? json) where T : class
    {
        var i = list.FindIndex(match);
        if (json is null) { if (i >= 0) list.RemoveAt(i); return; }
        var item = JsonSerializer.Deserialize<T>(json, Json)!;
        if (i < 0) { list.Add(item); return; }
        // Inhalt übernehmen, Objekt behalten: offene Formulare und Sprechblasen zeigen noch darauf.
        foreach (var p in typeof(T).GetProperties()) if (p.CanWrite) p.SetValue(list[i], p.GetValue(item));
    }

    // ---- Was als Nächstes klingelt
    public sealed record Alert(string Key, Guid Id, DateTime At, Reminder? Reminder, Occurrence? Occurrence);

    /// <summary>Alles, was jetzt klingeln soll, das Älteste zuerst.</summary>
    public List<Alert> Alerts()
    {
        var now = _now();
        var list = DueReminders().Select(r => new Alert($"r:{r.Id}:{r.NextAt.Ticks}", r.Id, r.NextAt, r, null)).ToList();
        foreach (var a in Data.Appointments)
            if (CalendarMath.Due(a, now) is { } o)
                list.Add(new Alert($"a:{a.Id}:{o.Start.Ticks}:{a.SnoozedUntil?.Ticks}", a.Id, a.SnoozedUntil ?? o.RemindAt!.Value, null, o));
        return [.. list.OrderBy(x => x.At)];
    }

    /// <summary>Wann der nächste Wecker gestellt werden muss.</summary>
    public DateTime? NextAlertAt()
    {
        var now = _now();
        var times = Data.Reminders.Select(r => r.NextAt).Where(t => t > now).ToList();
        foreach (var a in Data.Appointments)
        {
            if (a.LeadMinutes is not { } lead) continue;
            if (a.SnoozedUntil > now) times.Add(a.SnoozedUntil.Value);
            foreach (var o in CalendarMath.Between(a, now, now.AddDays(400).AddMinutes(lead)))
                if (o.RemindAt > now && !(o.Start <= a.Handled)) { times.Add(o.RemindAt.Value); break; }
        }
        return times.Count == 0 ? null : times.Min();
    }

    // ---- Todos
    public void AddTodo(string text)
    {
        Data.Todos.Add(new Todo { Text = text.Trim(), Created = _now() });
        Save();
    }

    public void SetTodo(Todo t, bool done)
    {
        if (t.Done == done) return;
        t.Done = done;
        t.DoneAt = done ? _now() : null;
        if (done) Log("todo", $"Todo erledigt: {t.Text}");
        Save();
    }

    public void RemoveTodo(Todo t) { Data.Todos.Remove(t); Save(); }
    public void ClearDoneTodos() { Data.Todos.RemoveAll(t => t.Done); Save(); }

    // ---- Erinnerungen
    public void AddReminder(string text, DateTime due, Repeat repeat)
    {
        Data.Reminders.Add(new Reminder { Text = text.Trim(), Due = due, Repeat = repeat });
        Save();
    }

    public void RemoveReminder(Reminder r) { Data.Reminders.Remove(r); Save(); }

    public void Snooze(Reminder r, int minutes)
    {
        r.SnoozedUntil = _now().AddMinutes(minutes);
        Log("erinnerung", $"{minutes} Min. geschlummert: {r.Text}");
        Save();
    }

    /// <summary>Erledigt: einmalige verschwinden, wiederkehrende springen auf den nächsten künftigen Termin.</summary>
    public void CompleteReminder(Reminder r)
    {
        Log("erinnerung", $"Erinnerung erledigt: {r.Text}");
        if (r.Repeat == Repeat.None) Data.Reminders.Remove(r);
        else
        {
            r.SnoozedUntil = null;
            var now = _now();
            do r.Due = Next(r.Due, r.Repeat); while (r.Due <= now);
        }
        Save();
    }

    public static DateTime Next(DateTime d, Repeat repeat)
    {
        switch (repeat)
        {
            case Repeat.Daily: return d.AddDays(1);
            case Repeat.Weekly: return d.AddDays(7);
            case Repeat.Weekdays:
                do d = d.AddDays(1); while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
                return d;
            default: return d;
        }
    }

    public IEnumerable<Reminder> DueReminders() =>
        Data.Reminders.Where(r => r.NextAt <= _now()).OrderBy(r => r.NextAt);

    // ---- Termine
    public List<Occurrence> AppointmentsOn(DateTime day) => CalendarMath.Between(Data.Appointments, day, day);

    /// <summary>Speichert einen neuen oder geänderten Termin und stellt seine Erinnerung neu.</summary>
    public void SaveAppointment(Appointment a)
    {
        if (!Data.Appointments.Contains(a)) Data.Appointments.Add(a);
        var now = _now();
        a.Handled = null;
        a.SnoozedUntil = null;
        // Vorlauf schon verstrichen: nicht sofort klingeln, sondern zum Beginn.
        if (CalendarMath.Due(a, now) is { } o)
        {
            if (o.Anchor > now) a.SnoozedUntil = o.Anchor; else a.Handled = o.Start;
        }
        Save();
    }

    public void RemoveAppointment(Appointment a) { Data.Appointments.Remove(a); Save(); }

    public void SkipOccurrence(Occurrence o)
    {
        o.Item.Skipped.Add(o.Start.Date);
        o.Item.SnoozedUntil = null;
        Save();
    }

    public void SnoozeAppointment(Appointment a, DateTime until) { a.SnoozedUntil = until; Save(); }

    public void ConfirmAppointment(Occurrence o)
    {
        o.Item.Handled = o.Start;
        o.Item.SnoozedUntil = null;
        Log("termin", $"Termin: {o.Item.Title}");
        Save();
    }

    public Occurrence? DueAppointment() =>
        Data.Appointments.Select(a => CalendarMath.Due(a, _now())).Where(o => o is not null).OrderBy(o => o!.Start).FirstOrDefault();

    // ---- Statistik
    static string Key(DateTime d) => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    public int BlocksOn(DateTime day) => Data.Blocks.GetValueOrDefault(Key(day)) + Data.OtherBlocks.Where(b => b.Key.StartsWith(Key(day))).Sum(b => b.Value);
    public int BlocksTotal => Data.Blocks.Values.Sum() + Data.OtherBlocks.Values.Sum();
    public void AddBlock()
    {
        var k = Key(_now());
        Data.Blocks[k] = Data.Blocks.GetValueOrDefault(k) + 1;
        Log("pomodoro", "Pomodoro-Block geschafft");
        Save();
    }

    public int BlocksThisWeek()
    {
        var today = _now().Date;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return Enumerable.Range(0, 7).Sum(i => BlocksOn(monday.AddDays(i)));
    }
}
