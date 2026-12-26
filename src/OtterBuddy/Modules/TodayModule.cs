using System.Windows;
using System.Windows.Controls;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

sealed class TodayModule(App app) : Module(app)
{
    TextBox _quick = null!;
    TextBlock _hint = null!;
    StackPanel _list = null!;
    const string Help = "Mit Zeitangabe wird es eine Erinnerung, ohne ein Todo.";

    public override string Id => "heute";
    public override string Title => "Heute";
    public override string Sub => DateTime.Now.ToString("dddd, d. MMMM", Ui.De);
    public override string Glyph => Glyphs.Day;

    public override FrameworkElement Open()
    {
        _quick = Ui.Field("z. B. morgen 9 Uhr Zahnarzt", Add);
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
        _hint.Text = q.Text.Length == 0 ? Help
            : q.Due is { } d ? $"Erinnerung „{q.Text}“: {Ui.When(d)}{RemindersModule.Suffix(q.Repeat)}"
            : $"Todo „{q.Text}“";
    }

    void Add()
    {
        var q = QuickParser.Parse(_quick.Text, DateTime.Now);
        if (q.Text.Length == 0) return;
        if (q.Due is { } d) Store.AddReminder(q.Text, d, q.Repeat); else Store.AddTodo(q.Text);
        _quick.Clear();
        _quick.Focus();
    }

    public override void Refresh()
    {
        _list.Children.Clear();
        var today = DateTime.Now.Date;
        var due = Store.Data.Reminders.Where(r => r.NextAt.Date <= today).OrderBy(r => r.NextAt).ToList();
        var open = Store.Data.Todos.Where(t => !t.Done).ToList();

        _list.Children.Add(Ui.Section("Erinnerungen"));
        if (due.Count == 0) _list.Children.Add(Ui.Empty("Heute klingelt nichts mehr."));
        foreach (var r in due) _list.Children.Add(RemindersModule.Card(App, r, null));

        _list.Children.Add(Ui.Section("Offene Todos"));
        if (open.Count == 0) _list.Children.Add(Ui.Empty("Alles erledigt."));
        foreach (var t in open.Take(5)) _list.Children.Add(TodosModule.Card(App, t));
        if (open.Count > 5) _list.Children.Add(Ui.Empty($"und {open.Count - 5} weitere unter Todos"));
    }
}
