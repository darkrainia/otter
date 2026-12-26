using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace OtterBuddy;

/// <summary>Die Würfel, die um den Otter schweben. Ein Klick wählt einen aus.</summary>
sealed class DiceWindow : Window
{
    const double Die = 46, Gap = 9, Pad = 34, OpenFor = 15;
    readonly Canvas _canvas = new();
    readonly List<(Button Button, Point Slot, ScaleTransform Scale, RotateTransform Turn)> _dice = [];
    readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    Point _origin;
    double _t, _idle;

    /// <summary>Augenzahl und Stelle auf dem Bildschirm.</summary>
    public event Action<int, Point>? Picked;

    /// <param name="figure">Der Otter auf dem Bildschirm.</param>
    /// <param name="paw">Von hier fliegen die Würfel los.</param>
    public DiceWindow(Rect figure, Point paw, Rect area)
    {
        Title = "Würfel";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        FontFamily = Ui.Res<FontFamily>("Ui");
        Content = _canvas;
        SourceInitialized += (_, _) => Native.MakeOverlay(this, true);

        var slots = Slots(figure, area, DieArt.All.Length);
        var box = new Rect(paw, new Size(0, 0));
        foreach (var s in slots) box.Union(s);
        box.Inflate(Pad, Pad);
        (Left, Top, Width, Height) = (box.X, box.Y, box.Width, box.Height);
        _origin = new Point(paw.X - box.X, paw.Y - box.Y);

        foreach (var (sides, slot) in DieArt.All.Zip(slots))
        {
            var (art, label) = DieArt.Build(sides);
            DieArt.Write(label, $"D{sides}");
            var scale = new ScaleTransform();
            var turn = new RotateTransform();
            var b = new Button
            {
                Content = new Viewbox { Child = art, Width = Die, Height = Die }, Cursor = Cursors.Hand, Focusable = false,
                Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) },
                RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { scale, turn } },
            };
            System.Windows.Automation.AutomationProperties.SetName(b, $"D{sides}");
            b.Click += (_, _) => Picked?.Invoke(sides, slot);
            _canvas.Children.Add(b);
            _dice.Add((b, new Point(slot.X - box.X, slot.Y - box.Y), scale, turn));
        }
        _timer.Tick += (_, _) => Step(.033);
        IsVisibleChanged += (_, _) => _timer.IsEnabled = IsVisible;
        Closed += (_, _) => _timer.Stop();
        Step(0);
    }

    internal void Step(double dt)
    {
        _t += dt;
        _idle = _dice.Any(d => d.Button.IsMouseOver) ? 0 : _idle + dt;
        if (_idle > OpenFor) { Close(); return; }
        for (var i = 0; i < _dice.Count; i++)
        {
            var (b, slot, scale, turn) = _dice[i];
            var p = Math.Clamp((_t - i * .05) / .4, 0, 1);
            var ease = 1 - Math.Pow(1 - p, 3);
            var hover = b.IsMouseOver;
            var bob = hover ? 0 : Math.Sin(_t * 2 + i * 1.3) * 4 * ease;     // unter der Maus hält er still
            Canvas.SetLeft(b, _origin.X + (slot.X - _origin.X) * ease - Die / 2);
            Canvas.SetTop(b, _origin.Y + (slot.Y - _origin.Y) * ease - Die / 2 + bob);
            var size = Math.Max(.01, ease) * (hover ? 1.18 : 1);
            scale.ScaleX = scale.ScaleY += (size - scale.ScaleY) * (p < 1 ? 1 : .35);
            turn.Angle = (1 - ease) * -260 + (hover ? 0 : Math.Sin(_t * 1.4 + i) * 6);
            b.Opacity = Math.Min(1, (OpenFor - _idle) * 2);
        }
    }

    /// <summary>
    /// Verteilt n Plätze auf einer Ellipse um den Otter. Sitzt er am Rand oder in der Ecke, wird nur der sichtbare
    /// Bogen genutzt und die Ellipse so weit vergrößert, bis alle nebeneinander passen.
    /// </summary>
    internal static List<Point> Slots(Rect figure, Rect area, int n)
    {
        const int steps = 720;
        var mid = new Point(figure.X + figure.Width / 2, figure.Y + figure.Height / 2);
        var free = area;
        free.Inflate(-Die / 2 - 5, -Die / 2 - 5);
        List<Point> best = [];
        for (var k = 1.0; k < 4; k += .05)
        {
            var (rx, ry) = ((figure.Width / 2 + 34) * k, (figure.Height / 2 + 30) * k);
            var ring = Enumerable.Range(0, steps).Select(i => (i + steps / 2) * 2 * Math.PI / steps)     // Start unten
                .Select(a => new Point(mid.X + rx * Math.Sin(a), mid.Y - ry * Math.Cos(a))).ToList();
            var gap = ring.FindIndex(p => !free.Contains(p));
            var closed = gap < 0;
            var run = new List<Point>();
            if (closed) run = [.. ring, ring[0]];
            else
            {
                var cur = new List<Point>();
                for (var i = 1; i <= steps; i++)
                {
                    var p = ring[(gap + i) % steps];
                    if (free.Contains(p)) { cur.Add(p); continue; }
                    if (cur.Count > run.Count) run = cur;
                    cur = [];
                }
            }
            if (run.Count < 2) continue;
            var length = run.Zip(run.Skip(1), (a, b) => (b - a).Length).Sum();
            var parts = closed ? n : n - 1;
            best = Along(run, n, length / parts, closed ? length / parts / 2 : 0);
            if (length / parts >= Die + Gap) return best;
        }
        return best.Count == n ? best : Enumerable.Range(0, n).Select(i => new Point(area.X + 40 + i * (Die + Gap), mid.Y)).ToList();
    }

    static List<Point> Along(List<Point> path, int n, double step, double start)
    {
        var result = new List<Point>();
        double walked = 0, next = start;
        for (var i = 0; i < path.Count && result.Count < n; i++)
        {
            if (i > 0) walked += (path[i] - path[i - 1]).Length;
            if (walked + 1e-6 < next) continue;
            result.Add(path[i]);
            next += step;
        }
        while (result.Count < n) result.Add(path[^1]);
        return result;
    }
}
