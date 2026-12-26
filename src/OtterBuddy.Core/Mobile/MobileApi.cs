using System.Globalization;
using System.Text.Json.Nodes;
using OtterBuddy.Core.Sync;

namespace OtterBuddy.Core.Mobile;

/// <summary>
/// Schnittstelle zwischen der Handy-Oberfläche (HTML) und dem gemeinsamen Kern. Jeder Aufruf hat einen Namen und JSON.
/// Zeiten gehen als lokale Zeit „yyyy-MM-ddTHH:mm“ hin und her.
/// </summary>
public sealed class MobileApi(Store store, Pomodoro pomodoro, SyncEngine sync, Func<DateTime>? clock = null)
{
    static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    const string Iso = "yyyy-MM-ddTHH:mm";
    readonly Func<DateTime> _now = clock ?? (() => DateTime.Now);

    static string S(DateTime d) => d.ToString(Iso, CultureInfo.InvariantCulture);
    static DateTime T(JsonNode? n) => DateTime.ParseExact((string)n!, Iso, CultureInfo.InvariantCulture);
    static string Str(JsonObject a, string k) => ((string?)a[k] ?? "").Trim();

    public string Call(string method, string args)
    {
        try
        {
            var a = string.IsNullOrEmpty(args) ? [] : JsonNode.Parse(args)!.AsObject();
            return (Run(method, a) ?? new JsonObject()).ToJsonString();
        }
        catch (Exception e) { return new JsonObject { ["error"] = e.Message }.ToJsonString(); }
    }

    JsonObject? Run(string method, JsonObject a)
    {
        Reminder? R() => store.Data.Reminders.Find(x => x.Id.ToString() == Str(a, "id"));
        Todo? Td() => store.Data.Todos.Find(x => x.Id.ToString() == Str(a, "id"));
        Appointment? Ap() => store.Data.Appointments.Find(x => x.Id.ToString() == Str(a, "id"));
        Occurrence? Oc() => Ap() is { } x ? new Occurrence(x, T(a["start"])) : null;
        switch (method)
        {
            case "state": return State();
            case "range": return Range(T(a["from"]), T(a["to"]));
            case "quickPreview": return Quick(Str(a, "text"), false);
            case "quickAdd": return Quick(Str(a, "text"), true);

            case "todoAdd": if (Str(a, "text").Length > 0) store.AddTodo(Str(a, "text")); return null;
            case "todoSet": if (Td() is { } t) store.SetTodo(t, (bool)a["done"]!); return null;
            case "todoRemove": if (Td() is { } t2) store.RemoveTodo(t2); return null;
            case "todoClear": store.ClearDoneTodos(); return null;

            case "reminderSave": return SaveReminder(a, R());
            case "reminderDone": if (R() is { } r) store.CompleteReminder(r); return null;
            case "reminderSnooze": if (R() is { } r2) store.Snooze(r2, (int)a["minutes"]!); return null;
            case "reminderRemove": if (R() is { } r3) store.RemoveReminder(r3); return null;

            case "appointmentSave": return SaveAppointment(a, Ap());
            case "appointmentRemove": if (Ap() is { } p) store.RemoveAppointment(p); return null;
            case "appointmentSkip": if (Oc() is { } o) store.SkipOccurrence(o); return null;
            case "appointmentConfirm": if (Oc() is { } o2) store.ConfirmAppointment(o2); return null;
            case "appointmentSnooze": if (Ap() is { } p2) store.SnoozeAppointment(p2, _now().AddMinutes((int)a["minutes"]!)); return null;

            case "pomodoro":
                switch (Str(a, "do"))
                {
                    case "start": pomodoro.StartWork(); break;
                    case "pause": pomodoro.TogglePause(); break;
                    case "skip": pomodoro.Skip(); break;
                    case "stop": pomodoro.Stop(); break;
                }
                return null;

            case "settings":
                var s = store.Settings;
                if (a["work"] is { } w) s.WorkMinutes = Math.Clamp((int)w, 5, 120);
                if (a["short"] is { } sh) s.ShortBreakMinutes = Math.Clamp((int)sh, 1, 60);
                if (a["long"] is { } l) s.LongBreakMinutes = Math.Clamp((int)l, 5, 120);
                if (a["blocks"] is { } b) s.BlocksUntilLongBreak = Math.Clamp((int)b, 1, 10);
                if (a.ContainsKey("lead")) s.DefaultLeadMinutes = (int?)a["lead"];
                store.Save();
                return null;

            case "pair":
                if (Pairing.Parse(Str(a, "code")) is not { } pair) return Fail("Das ist kein Code vom Otter am PC.");
                sync.Pair(pair);
                return null;
            case "unpair": sync.Unpair(); return null;
            default: return Fail($"Unbekannter Aufruf {method}");
        }
    }

    static JsonObject Fail(string s) => new() { ["error"] = s };

    // ---- Anzeigen
    JsonObject State()
    {
        var now = _now();
        var s = store.Settings;
        JsonArray Arr(IEnumerable<JsonNode?> n) => new([.. n]);
        var today = now.Date;
        return new JsonObject
        {
            ["now"] = S(now),
            ["reminders"] = Arr(store.Data.Reminders.OrderBy(r => r.NextAt).Select(r => new JsonObject
            {
                ["id"] = r.Id.ToString(), ["text"] = r.Text, ["due"] = S(r.Due), ["at"] = S(r.NextAt), ["repeat"] = (int)r.Repeat,
                ["snoozed"] = r.SnoozedUntil > now, ["overdue"] = r.NextAt <= now, ["when"] = When(r.NextAt, now),
            })),
            ["todos"] = Arr(store.Data.Todos.OrderBy(t => t.Done).ThenBy(t => t.Done ? -(t.DoneAt ?? t.Created).Ticks : 0).Select(t =>
                new JsonObject { ["id"] = t.Id.ToString(), ["text"] = t.Text, ["done"] = t.Done })),
            ["today"] = Arr(store.AppointmentsOn(today).Select(o => Occ(o, now))),
            ["days"] = Arr(Enumerable.Range(-6, 7).Select(i => today.AddDays(i)).Select(d => new JsonObject
            { ["label"] = d == today ? "Heute" : d.ToString("ddd", De), ["n"] = store.BlocksOn(d) })),
            ["week"] = store.BlocksThisWeek(), ["total"] = store.BlocksTotal,
            ["log"] = Arr(store.Data.Log.Take(60).Select(l => new JsonObject { ["at"] = S(l.At), ["kind"] = l.Kind, ["text"] = l.Text })),
            ["settings"] = new JsonObject
            {
                ["work"] = s.WorkMinutes, ["short"] = s.ShortBreakMinutes, ["long"] = s.LongBreakMinutes,
                ["blocks"] = s.BlocksUntilLongBreak, ["lead"] = s.DefaultLeadMinutes,
            },
            ["pomodoro"] = new JsonObject
            {
                ["phase"] = (int)pomodoro.Phase, ["paused"] = pomodoro.Paused, ["left"] = (long)pomodoro.Left.TotalMilliseconds,
                ["total"] = (long)pomodoro.Total.TotalMilliseconds, ["round"] = pomodoro.Round,
            },
            ["sync"] = new JsonObject
            {
                ["paired"] = sync.Paired, ["ok"] = sync.LastOk is { } ok ? $"{ok:HH:mm}" : null, ["error"] = sync.Error?.Message,
            },
            ["saveError"] = store.SaveError,
        };
    }

    static JsonObject Occ(Occurrence o, DateTime now) => new()
    {
        ["id"] = o.Item.Id.ToString(), ["title"] = o.Item.Title, ["start"] = S(o.Start), ["end"] = S(o.End), ["allDay"] = o.Item.AllDay,
        ["lastDay"] = S(o.LastDay), ["place"] = o.Item.Place, ["note"] = o.Item.Note, ["series"] = (int)o.Item.Series, ["lead"] = o.Item.LeadMinutes,
        ["seriesStart"] = S(o.Item.Start), ["seriesEnd"] = S(o.Item.End), ["past"] = o.Over <= now, ["span"] = Span(o),
    };

    JsonObject Range(DateTime from, DateTime to) =>
        new() { ["items"] = new JsonArray([.. CalendarMath.Between(store.Data.Appointments, from, to).Select(o => Occ(o, _now()))]) };

    // ---- Eintragen
    JsonObject Quick(string text, bool add)
    {
        var now = _now();
        var q = QuickParser.Parse(text, now);
        JsonObject Say(string label, bool ok = true) => new() { ["label"] = label, ["ok"] = ok };
        if (q.Text.Length == 0) return Say("", false);
        if (q.Kind == QuickKind.Todo)
        {
            if (add) store.AddTodo(q.Text);
            return Say($"Todo „{q.Text}“");
        }
        if (q.Due is not { } due) return Say("Sag noch, wann. Zum Beispiel „Freitag 15 Uhr“.", false);
        if (q.Kind == QuickKind.Reminder)
        {
            if (add) store.AddReminder(q.Text, due, q.Repeat);
            return Say($"Erinnerung „{q.Text}“: {When(due, now)}" + q.Repeat switch { Repeat.Daily => ", täglich", Repeat.Weekdays => ", Mo–Fr", Repeat.Weekly => ", wöchentlich", _ => "" });
        }
        var a = q.ToAppointment(store.Settings.DefaultLeadMinutes);
        if (add) store.SaveAppointment(a);
        return Say($"Kalender „{a.Title}“: {a.Start.ToString(a.Start.Year == now.Year ? "dddd, d. MMMM" : "dddd, d. MMMM yyyy", De)}, {Span(new Occurrence(a, a.Start))}"
            + (a.Series == Series.Weekly ? ", wöchentlich" : ""));
    }

    JsonObject? SaveReminder(JsonObject a, Reminder? r)
    {
        var (text, due, repeat, now) = (Str(a, "text"), T(a["due"]), (Repeat)(int)a["repeat"]!, _now());
        if (text.Length == 0) return Fail("Woran soll ich dich erinnern?");
        if (due <= now)
        {
            if (repeat == Repeat.None) return Fail("Dieser Zeitpunkt ist schon vorbei.");
            while (due <= now) due = Store.Next(due, repeat);
        }
        if (r is null) store.AddReminder(text, due, repeat);
        else
        {
            (r.Text, r.Due, r.Repeat, r.SnoozedUntil) = (text, due, repeat, null);
            store.Save();
        }
        return null;
    }

    JsonObject? SaveAppointment(JsonObject a, Appointment? x)
    {
        var (title, from, to, allDay, series) = (Str(a, "title"), T(a["start"]), T(a["end"]), (bool)a["allDay"]!, (Series)(int)a["series"]!);
        if (title.Length == 0) return Fail("Wie soll der Termin heißen?");
        if (allDay) (from, to) = (from.Date, to.Date);
        if (to < from) return Fail("Das Ende liegt vor dem Beginn.");
        var max = series switch { Series.Weekly => 7, Series.Monthly => 28, Series.Yearly => 365, _ => int.MaxValue };
        if ((to - from).TotalDays + (allDay ? 1 : 0) > max) return Fail("Der Termin ist länger als sein Wiederholungsabstand.");
        x ??= new Appointment();
        (x.Title, x.Start, x.End, x.AllDay, x.Series) = (title, from, to, allDay, series);
        (x.Place, x.Note, x.LeadMinutes) = (Str(a, "place"), Str(a, "note"), (int?)a["lead"]);
        store.SaveAppointment(x);
        return null;
    }

    // ---- Texte
    static string When(DateTime d, DateTime now)
    {
        var days = (d.Date - now.Date).Days;
        var day = days switch
        {
            0 => "heute", 1 => "morgen", -1 => "gestern", > 1 and < 7 => d.ToString("dddd", De),
            _ => d.ToString(d.Year == now.Year ? "ddd, d. MMM" : "d. MMM yyyy", De),
        };
        return $"{day}, {d:HH:mm}";
    }

    static string Span(Occurrence o)
    {
        var several = o.LastDay > o.Start.Date;
        string D(DateTime d) => d.ToString("ddd, d. MMM", De);
        if (o.Item.AllDay) return several ? $"{D(o.Start)} bis {D(o.End)}" : "ganztägig";
        if (o.End <= o.Start) return $"{o.Start:HH:mm}";
        return several ? $"{D(o.Start)} {o.Start:HH:mm} bis {D(o.End)} {o.End:HH:mm}" : $"{o.Start:HH:mm}–{o.End:HH:mm}";
    }

    /// <summary>Überschrift und Text für die Benachrichtigung.</summary>
    public static (string Title, string Body) Describe(Store.Alert x, DateTime now)
    {
        if (x.Reminder is { } r) return (r.Text, now - r.NextAt < TimeSpan.FromMinutes(2) ? "Jetzt ist es so weit." : $"War fällig: {When(r.Due, now)}");
        var o = x.Occurrence!;
        var body = o.Item.AllDay ? $"{When(o.Start, now).Split(", 00")[0]}, ganztägig" : o.Start <= now ? $"Hat um {o.Start:HH:mm} begonnen." : $"{When(o.Start, now)}";
        if (o.Item.Place.Length > 0) body += $" · {o.Item.Place}";
        return (o.Item.Title, char.ToUpper(body[0]) + body[1..]);
    }
}
