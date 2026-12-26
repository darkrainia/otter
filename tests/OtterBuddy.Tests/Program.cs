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
void Q(string s, string text, DateTime? due, Repeat r = Repeat.None) => Eq(QuickParser.Parse(s, now), new QuickEntry(text, due, r), s);

Q("Milch kaufen", "Milch kaufen", null);
Q("in 20 min Tee", "Tee", now.AddMinutes(20));
Q("Wäsche in 2 Stunden", "Wäsche", now.AddHours(2));
Q("um 18:30 Müll rausbringen", "Müll rausbringen", D(12, 26, 18, 30));
Q("Müll rausbringen um 9", "Müll rausbringen", D(12, 27, 9));
Q("morgen 9 Uhr Zahnarzt", "Zahnarzt", D(12, 27, 9));
Q("morgen Oma anrufen", "Oma anrufen", D(12, 27, 9));
Q("übermorgen um 8 Sport", "Sport", D(12, 28, 8));
Q("heute aufräumen", "heute aufräumen", null);
Q("Bericht für Montag", "Bericht für Montag", null);
Q("am Montag Bericht", "Bericht", D(12, 28, 9));
Q("Samstag 10:00 Markt", "Markt", D(1, 2, 10, 0, 2027));
Q("täglich um 9 Medis", "Medis", D(12, 27, 9), Repeat.Daily);
Q("jeden Montag 8 Uhr Meeting", "Meeting", D(12, 28, 8), Repeat.Weekly);
Q("werktags 7:00 Aufstehen", "Aufstehen", D(12, 28, 7), Repeat.Weekdays);
Q("31.12. 20 Uhr Party", "Party", D(12, 31, 20));
Q("am 03.01. Rechnung", "Rechnung", D(1, 3, 9, 0, 2027));
Q("31.02. Unsinn", "31.02. Unsinn", null);
Q("3 Äpfel kaufen", "3 Äpfel kaufen", null);
Q("um 18:30", "um 18:30", D(12, 26, 18, 30));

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

Console.WriteLine($"{ok} ok, {bad} fehlgeschlagen");
return bad == 0 ? 0 : 1;
