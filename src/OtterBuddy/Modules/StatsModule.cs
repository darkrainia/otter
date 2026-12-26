using System.Windows;
using System.Windows.Controls;

namespace OtterBuddy.Modules;

sealed class StatsModule(App app) : Module(app)
{
    StackPanel _root = null!;

    public override string Id => "statistik";
    public override string Title => "Statistik";
    public override string Sub => "Deine geschafften Pomodoro-Blöcke.";
    public override string Glyph => Glyphs.Chart;

    public override FrameworkElement Open() => _root = new StackPanel();

    public override void Refresh()
    {
        _root.Children.Clear();
        var today = DateTime.Now.Date;
        var tiles = new Grid();
        void Tile(int col, string label, int value)
        {
            tiles.ColumnDefinitions.Add(new ColumnDefinition());
            var c = Ui.Card(Ui.Col(Ui.Text(value.ToString(), 26, "Text", true), Ui.Text(label, 12, "Text2")));
            c.Margin = new Thickness(col == 0 ? 0 : 4, 0, col == 2 ? 0 : 4, 0);
            Grid.SetColumn(c, col);
            tiles.Children.Add(c);
        }
        Tile(0, "Heute", Store.BlocksOn(today));
        Tile(1, "Diese Woche", Store.BlocksThisWeek());
        Tile(2, "Insgesamt", Store.Data.Blocks.Values.Sum());
        _root.Children.Add(tiles);
        _root.Children.Add(Ui.Section("Blöcke, letzte 7 Tage"));

        var days = Enumerable.Range(-6, 7).Select(i => today.AddDays(i)).ToList();
        var max = Math.Max(4, days.Max(Store.BlocksOn));
        var chart = new Grid { Height = 190 };
        foreach (var (d, i) in days.Select((d, i) => (d, i)))
        {
            chart.ColumnDefinitions.Add(new ColumnDefinition());
            var n = Store.BlocksOn(d);
            var value = Ui.Text(n.ToString(), 12, n > 0 ? "Text" : "Text3", true);
            var bar = new Border
            {
                Height = Math.Max(3, 130.0 * n / max), Width = 30, Margin = new Thickness(0, 4, 0, 6), CornerRadius = new CornerRadius(5, 5, 0, 0),
                Background = Ui.B(n == 0 ? "FillHover" : "Accent"), Opacity = d == today || n == 0 ? 1 : .6,
            };
            var label = Ui.Text(d == today ? "Heute" : d.ToString("ddd", Ui.De), 12, d == today ? "Text" : "Text2");
            foreach (var t in new[] { value, label }) t.HorizontalAlignment = HorizontalAlignment.Center;
            var col = Ui.Col(value, bar, label);
            col.VerticalAlignment = VerticalAlignment.Bottom;
            Grid.SetColumn(col, i);
            chart.Children.Add(col);
        }
        var card = Ui.Card(chart);
        card.Padding = new Thickness(12);
        _root.Children.Add(card);
    }
}
