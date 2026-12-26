using System.Windows;
using System.Windows.Controls;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

sealed class TodosModule(App app) : Module(app)
{
    TextBox _text = null!;
    StackPanel _list = null!;

    public override string Id => "todos";
    public override string Title => "Todos";
    public override string Sub => "Abhaken macht den Otter glücklich.";
    public override string Glyph => Glyphs.Check;
    public override string? Badge => Store.Data.Todos.Count(t => !t.Done) is > 0 and var n ? n.ToString() : null;

    public override FrameworkElement Open()
    {
        _text = Ui.Field("Was ist zu tun?", Add);
        _list = new StackPanel();
        return Ui.Col(Ui.Bar(null, _text, Ui.Btn("Hinzufügen", Add, true), 8), _list);
    }

    public override void Focus() => _text.Focus();

    void Add()
    {
        if (_text.Text.Trim().Length == 0) return;
        Store.AddTodo(_text.Text);
        _text.Clear();
    }

    public override void Refresh()
    {
        _list.Children.Clear();
        var open = Store.Data.Todos.Where(t => !t.Done).ToList();
        var done = Store.Data.Todos.Where(t => t.Done).OrderByDescending(t => t.DoneAt).ToList();
        _list.Children.Add(Ui.Section("Offen"));
        if (open.Count == 0) _list.Children.Add(Ui.Empty(done.Count > 0 ? "Alles erledigt." : "Noch keine Todos."));
        foreach (var t in open) _list.Children.Add(Card(App, t));
        if (done.Count == 0) return;
        var head = Ui.Bar(null, Ui.Section("Erledigt"), Ui.Btn("Erledigte entfernen", Store.ClearDoneTodos));
        head.Margin = new Thickness(0, 6, 0, 6);
        _list.Children.Add(head);
        foreach (var t in done) _list.Children.Add(Card(App, t));
    }

    public static Border Card(App app, Todo t)
    {
        var text = Ui.Text(t.Text, 13, t.Done ? "Text3" : "Text");
        if (t.Done) text.TextDecorations = TextDecorations.Strikethrough;
        var tick = Ui.Tick(t.Text, t.Done, on =>
        {
            if (on) app.Otter.Celebrate();
            app.Store.SetTodo(t, on);
        });
        return Ui.Card(Ui.Bar(tick, text, Ui.IconBtn(Glyphs.Delete, "Löschen", () => app.Store.RemoveTodo(t))));
    }
}
