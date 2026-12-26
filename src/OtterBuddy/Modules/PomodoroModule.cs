using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

sealed class PomodoroModule(App app) : Module(app)
{
    const double Size = 176, Stroke = 9;
    Path _arc = null!;
    TextBlock _time = null!, _phase = null!;
    StackPanel _buttons = null!, _dots = null!;

    public override string Id => "pomodoro";
    public override string Title => "Pomodoro";
    public override string Sub => "Konzentriert arbeiten, dann Pause machen.";
    public override string Glyph => Glyphs.Timer;
    public override string? Badge => App.Pomodoro.Phase == Phase.Idle ? null : App.Pomodoro.Running ? "läuft" : "hält";

    public override FrameworkElement Open()
    {
        var s = Store.Settings;
        _arc = new Path { StrokeThickness = Stroke, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        _time = Ui.Text("", 38, "Text", true);
        _time.HorizontalAlignment = HorizontalAlignment.Center;
        _phase = Ui.Text("", 12, "Text2");
        _phase.HorizontalAlignment = HorizontalAlignment.Center;
        _dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 9, 0, 0) };
        var middle = Ui.Col(_phase, _time, _dots);
        middle.VerticalAlignment = VerticalAlignment.Center;
        var ring = new Grid { Width = Size, Height = Size, HorizontalAlignment = HorizontalAlignment.Center };
        ring.Children.Add(new Ellipse { Stroke = Ui.B("FillHover"), StrokeThickness = Stroke });
        ring.Children.Add(_arc);
        ring.Children.Add(middle);

        _buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 6) };

        UIElement Line(string label, int value, int min, int max, int step, Action<int> set) =>
            Ui.Bar(null, Ui.Text(label), Ui.Stepper(label, value, min, max, step, v => { set(v); Store.Save(); }));
        var lengths = Ui.Card(Ui.Col(
            Line("Arbeiten (Minuten)", s.WorkMinutes, 5, 120, 5, v => s.WorkMinutes = v),
            Line("Pause (Minuten)", s.ShortBreakMinutes, 1, 60, 1, v => s.ShortBreakMinutes = v),
            Line("Lange Pause (Minuten)", s.LongBreakMinutes, 5, 120, 5, v => s.LongBreakMinutes = v),
            Line("Blöcke bis zur langen Pause", s.BlocksUntilLongBreak, 1, 10, 1, v => s.BlocksUntilLongBreak = v)));
        return Ui.Col(ring, _buttons, Ui.Section("Längen, gelten ab der nächsten Phase"), lengths);
    }

    public override void Refresh()
    {
        var p = App.Pomodoro;
        _phase.Text = p.Phase switch
        {
            Phase.Work => "Arbeiten",
            Phase.ShortBreak => "Pause",
            Phase.LongBreak => "Lange Pause",
            _ => "Bereit",
        } + (p.Suspended && p.Phase != Phase.Idle ? " (nicht stören)" : p.Paused ? " (angehalten)" : "");

        _dots.Children.Clear();
        for (var i = 0; i < Store.Settings.BlocksUntilLongBreak; i++)
            _dots.Children.Add(new Ellipse { Width = 8, Height = 8, Margin = new Thickness(3, 0, 3, 0), Fill = Ui.B(i < p.Round ? "Accent" : "FillHover") });

        _buttons.Children.Clear();
        void Add(string t, string g, Action a, bool primary = false)
        {
            var b = Ui.Btn(t, a, primary, g);
            b.Margin = new Thickness(4, 0, 4, 0);
            _buttons.Children.Add(b);
        }
        if (p.Phase == Phase.Idle) Add("Block starten", Glyphs.Play, p.StartWork, true);
        else
        {
            if (p.Paused) Add("Weiter", Glyphs.Play, p.TogglePause, true); else Add("Anhalten", Glyphs.Pause, p.TogglePause);
            Add("Überspringen", Glyphs.Skip, p.Skip);
            Add("Beenden", Glyphs.Stop, p.Stop);
        }
        Tick();
    }

    public override void Tick()
    {
        var p = App.Pomodoro;
        var idle = p.Phase == Phase.Idle;
        _time.Text = Ui.Clock(idle ? TimeSpan.FromMinutes(Store.Settings.WorkMinutes) : p.Left);
        _arc.Stroke = Ui.B(p.Phase is Phase.ShortBreak or Phase.LongBreak ? "Ok" : "Accent");
        _arc.Data = Arc(idle || p.Total <= TimeSpan.Zero ? 0 : p.Left / p.Total);
    }

    static Geometry Arc(double part)
    {
        if (part <= 0.001) return Geometry.Empty;
        const double r = (Size - Stroke) / 2, c = Size / 2;
        if (part >= 0.999) return new EllipseGeometry(new Point(c, c), r, r);
        var a = part * 2 * Math.PI;
        var fig = new PathFigure { StartPoint = new Point(c, c - r) };
        fig.Segments.Add(new ArcSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, part > .5, SweepDirection.Clockwise, true));
        return new PathGeometry([fig]);
    }
}
