using System.Windows;
using System.Windows.Controls;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

sealed class TodayModule(App app) : Module(app)
{
    TextBox _quick = null!;
    TextBlock _hint = null!;
    StackPanel _list = null!;
    const string Help = "Mit Tag: Kalender. Nur mit Uhrzeit: Erinnerung. Sonst: Todo.";

    public override string Id => "heute";
    public override string Title => "Heute";
    public override string Sub => DateTime.Now.ToString("dddd, d. MMMM", Ui.De);
    public override string Glyph => Glyphs.Day;

    public override FrameworkElement Open()
    {
        _quick = Ui.Field("z. B. am 31.12. um 16 Uhr Essen bei Mama", Add);
        _hint = Ui.Text(Help, 12, "Text3");
        _hint.Margin = new Thickness(2, 6, 0, 0);
        _quick.TextChanged += (_, _) => Preview();
        _list = new StackPanel();
        return Ui.Col(Ui.Bar(null, _quick, Ui.Btn("Merken", Add, true), 8), _hint, _list);
    }

    public override void Focus() => _quick.Focus();

    void Preview()
    {
        var q = QuickParser.Parse(_quick.Text, DateTime.Now);
        _hint.Text = q.Text.Length == 0 ? Help : q switch
        {
            { Kind: QuickKind.Todo } => $"Todo „{q.Text}“",
            { Due: null } => "Sag noch, wann. Zum Beispiel „Freitag 15 Uhr“.",
            { Kind: QuickKind.Reminder } => $"Erinnerung „{q.Text}“: {Ui.When(q.Due.Value)}{RemindersModule.Suffix(q.Repeat)}",
            _ => Describe(q.ToAppointment(null)),
        };
    }

    static string Describe(Appointment a) =>
        $"Kalender „{a.Title}“: {a.Start.ToString(a.Start.Year == DateTime.Now.Year ? "dddd, d. MMMM" : "dddd, d. MMMM yyyy", Ui.De)}, {CalendarModule.Span(new Occurrence(a, a.Start))}{(a.Series == Series.Weekly ? ", wöchentlich" : "")}";

    void Add()
    {
        var q = QuickParser.Parse(_quick.Text, DateTime.Now);
        if (q.Text.Length == 0 || q.Kind != QuickKind.Todo && q.Due is null) return;
        var done = "";
        switch (q.Kind)
        {
            case QuickKind.Todo: Store.AddTodo(q.Text); break;
            case QuickKind.Reminder: Store.AddReminder(q.Text, q.Due!.Value, q.Repeat); break;
            default:
                var a = q.ToAppointment(Store.Settings.DefaultLeadMinutes);
                Store.SaveAppointment(a);
                done = "Eingetragen. " + Describe(a);     // steht sonst auf einer anderen Seite
                break;
        }
        _quick.Clear();
        if (done.Length > 0) _hint.Text = done;
        _quick.Focus();
    }

    public override void Refresh()
    {
        _list.Children.Clear();
        var today = DateTime.Now.Date;
        var due = Store.Data.Reminders.Where(r => r.NextAt.Date <= today).OrderBy(r => r.NextAt).ToList();
        var open = Store.Data.Todos.Where(t => !t.Done).ToList();

        var dates = Store.AppointmentsOn(today);
        if (dates.Count > 0) _list.Children.Add(Ui.Section("Termine"));
        foreach (var o in dates) _list.Children.Add(CalendarModule.Card(App, o, today, null));

        _list.Children.Add(Ui.Section("Erinnerungen"));
        if (due.Count == 0) _list.Children.Add(Ui.Empty("Heute klingelt nichts mehr."));
        foreach (var r in due) _list.Children.Add(RemindersModule.Card(App, r, null));

        _list.Children.Add(Ui.Section("Offene Todos"));
        if (open.Count == 0) _list.Children.Add(Ui.Empty("Alles erledigt."));
        foreach (var t in open.Take(5)) _list.Children.Add(TodosModule.Card(App, t));
        if (open.Count > 5) _list.Children.Add(Ui.Empty($"und {open.Count - 5} weitere unter Todos"));
    }
}
