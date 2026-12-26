// Bewusst ohne Test-Framework: `dotnet run --project tests/OtterBuddy.Tests`
using OtterBuddy.Core;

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

Console.WriteLine($"{ok} ok, {bad} fehlgeschlagen");
return bad == 0 ? 0 : 1;
