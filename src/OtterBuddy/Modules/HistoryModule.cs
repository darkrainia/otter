using System.Windows;
using System.Windows.Controls;

namespace OtterBuddy.Modules;

sealed class HistoryModule(App app) : Module(app)
{
    StackPanel _root = null!;

    public override string Id => "verlauf";
    public override string Title => "Verlauf";
    public override string Sub => "Was du zuletzt erledigt hast.";
    public override string Glyph => Glyphs.History;

    public override FrameworkElement Open() => _root = new StackPanel();

    public override void Refresh()
    {
        _root.Children.Clear();
        if (Store.Data.Log.Count == 0) { _root.Children.Add(Ui.Empty("Hier erscheint, was du erledigst.")); return; }
        foreach (var day in Store.Data.Log.Take(60).GroupBy(e => e.At.Date))
        {
            var head = Ui.Section(day.Key == DateTime.Now.Date ? "Heute" : day.Key.ToString("dddd, d. MMMM", Ui.De));
            if (_root.Children.Count == 0) head.Margin = new Thickness(2, 0, 0, 7);
            _root.Children.Add(head);
            foreach (var e in day)
            {
                var icon = e.Kind switch { "todo" => Glyphs.Check, "pomodoro" => Glyphs.Timer, "termin" => Glyphs.Calendar, _ => Glyphs.Bell };
                var row = Ui.Bar(Ui.Glyph(icon), Ui.Text(e.Text), Ui.Text(e.At.ToString("HH:mm"), 12, "Text2"));
                row.Margin = new Thickness(4, 0, 6, 9);
                _root.Children.Add(row);
            }
        }
    }
}
