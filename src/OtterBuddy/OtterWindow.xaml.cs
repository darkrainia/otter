using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace OtterBuddy;

/// <summary>Der Otter selbst: Bild, Animation, Ziehen und Klicken.</summary>
public partial class OtterWindow : Window
{
    const double Fps = 30;
    readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1 / Fps) };
    readonly Random _rnd = new();
    readonly TextBlock[] _bits = new TextBlock[4];
    double _t, _blinkAt = 2, _happyUntil, _lastTouch, _nextWag = 4;
    Point _down;
    bool _pressed;

    /// <summary>Erinnerung wartet: der Otter wackelt auffordernd.</summary>
    public bool Urgent { get; set; }
    /// <summary>Pause: der Otter schläft.</summary>
    public bool OnBreak { get; set; }
    public bool StayAwake { get; set; }
    public bool Asleep { get; private set; }

    public event Action? Clicked;
    /// <summary>Gefallen: Seitenzahl des Würfels und Ergebnis. Die Münze hat 2 Seiten (1 = Kopf, 2 = Zahl).</summary>
    public event Action<int, int>? Played;
    /// <summary>Linke Pfote gedrückt, Stelle auf dem Bildschirm.</summary>
    public event Action<Point>? DiceRequested;
    /// <summary>Der Otter wird gleich gezogen.</summary>
    public event Action? DragStarted;

    // Vorder- und Hinterpfoten im Otter-Bild (456 x 598), links und rechts vom Betrachter aus
    static readonly Rect[] LeftPaws = [new(116, 372, 86, 74), new(64, 506, 102, 90)];
    static readonly Rect[] RightPaws = [new(224, 372, 90, 74), new(250, 506, 102, 90)];
    const double RollTime = 1.1, ToyTime = 5;
    double _toyStart = -100;
    TextBlock? _number;
    int _sides, _result;
    bool _toyDone = true;
    Point _toyFrom;

    public event Action? MenuRequested;
    public event Action? Dropped;

    public OtterWindow()
    {
        InitializeComponent();
        foreach (var img in Stage.Children.OfType<Image>())
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        for (var i = 0; i < _bits.Length; i++)
        {
            _bits[i] = new TextBlock { FontWeight = FontWeights.Bold, Opacity = 0 };
            Particles.Children.Add(_bits[i]);
        }
        SourceInitialized += (_, _) => Native.MakeOverlay(this, true);
        _timer.Tick += (_, _) => Step(1 / Fps);
        IsVisibleChanged += (_, _) => _timer.IsEnabled = IsVisible;

        Box.MouseLeftButtonDown += (_, e) => { _down = e.GetPosition(this); _pressed = true; Box.CaptureMouse(); };
        Box.MouseMove += (_, e) =>
        {
            if (!_pressed || e.LeftButton != MouseButtonState.Pressed) return;
            if ((e.GetPosition(this) - _down).Length < 5) return;
            _pressed = false;
            Box.ReleaseMouseCapture();
            Touch();
            DragStarted?.Invoke();
            DragMove();
            Dropped?.Invoke();
        };
        Box.MouseLeftButtonUp += (_, e) =>
        {
            Box.ReleaseMouseCapture();
            if (!_pressed) return;
            _pressed = false;
            Touch();
            var p = e.GetPosition(Stage);
            if (LeftPaws.Any(r => r.Contains(p))) DiceRequested?.Invoke(ToScreen(p));
            else if (RightPaws.Any(r => r.Contains(p))) Play(2, p);
            else Clicked?.Invoke();
        };
        Box.MouseRightButtonUp += (_, _) => { Touch(); MenuRequested?.Invoke(); };
    }

    /// <summary>Die sichtbare Figur in Bildschirmkoordinaten.</summary>
    public Rect Figure => new(Left + Root.Margin.Left, Top + Root.Margin.Top, Box.ActualWidth, Box.ActualHeight);

    public void SetSize(int width) => Box.Width = width;
    public void Touch() => _lastTouch = _t;
    public void Celebrate() { _happyUntil = _t + 2.6; Touch(); }

    public void SetBadge(string? icon, string? text)
    {
        // Hidden statt Collapsed, damit der Otter nicht springt.
        Badge.Visibility = icon is null ? Visibility.Hidden : Visibility.Visible;
        BadgeIcon.Text = icon ?? "";
        BadgeText.Text = text ?? "";
        BadgeText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    double StageScale => Box.ActualWidth / Stage.Width;
    Point ToScreen(Point stage) => new(Figure.X + stage.X * StageScale, Figure.Y + stage.Y * StageScale);

    /// <summary>Wirft einen Würfel, der an dieser Stelle des Bildschirms schwebt.</summary>
    public void Roll(int sides, Point screen)
    {
        var p = new Point((screen.X - Figure.X) / StageScale, (screen.Y - Figure.Y) / StageScale);
        Play(sides, new Point(Math.Clamp(p.X, 0, Stage.Width), Math.Clamp(p.Y, 60, Stage.Height - 60)));
    }

    public void Play(int sides, Point from)
    {
        if (!_toyDone) return;
        Touch();
        _sides = sides;
        _result = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, sides + 1);
        DieBox.Children.Clear();
        _number = null;
        if (sides > 2)
        {
            var (art, label) = DieArt.Build(sides);
            DieBox.Children.Add(art);
            _number = label;
        }
        _toyFrom = from;
        _toyStart = _t;
        _toyDone = false;
        Show(Coin, sides == 2);
    }

    void StepToy()
    {
        var t = _t - _toyStart;
        Show(ToyBox, t < ToyTime);
        if (t >= ToyTime) return;
        var p = Math.Min(1, t / RollTime);
        var ease = 1 - Math.Pow(1 - p, 2);
        Canvas.SetLeft(ToyBox, _toyFrom.X + (216 - _toyFrom.X) * ease - 100);
        Canvas.SetTop(ToyBox, _toyFrom.Y + (468 - _toyFrom.Y) * ease - Math.Sin(p * Math.PI) * 330 - 100);
        var size = .45 + .4 * ease;
        var side = _result;
        if (_number is not null)
        {
            ToyTurn.Angle = (1 - ease) * -900;
            if (p < .85) side = _rnd.Next(1, _sides + 1);
            DieArt.Write(_number, side.ToString());
            ToyScale.ScaleX = ToyScale.ScaleY = size;
        }
        else
        {
            var spin = (1 - ease) * Math.PI * 9;        // endet flach mit dem Ergebnis nach oben
            ToyTurn.Angle = 0;
            ToyScale.ScaleX = size;
            ToyScale.ScaleY = size * Math.Max(.06, Math.Abs(Math.Cos(spin)));
            if (Math.Cos(spin) < 0) side = 3 - side;
            Show(CoinHead, side == 1);
            Show(CoinTail, side == 2);
        }
        ToyBox.Opacity = Math.Clamp((ToyTime - t) * 2, 0, 1);
        if (p < 1 || _toyDone) return;
        _toyDone = true;
        Played?.Invoke(_sides, _result);
    }

    /// <summary>Ein Bild der Animation. Öffentlich, damit sich Zustände auch ohne Warten rendern lassen.</summary>
    public void Step(double dt)
    {
        _t += dt;
        var f = Figure;
        var eye = new Point(f.X + f.Width / 2, f.Y + f.Height * .27);
        var d = Native.Cursor(this) - eye;
        var near = d.Length < f.Width * 1.1;
        var happy = _t < _happyUntil;
        Asleep = !Urgent && !happy && !near && !StayAwake && (OnBreak || _t - _lastTouch > 600);

        // Atmen, im Schlaf langsamer und tiefer
        var breath = Asleep ? Math.Sin(_t * 1.3) * .018 : Math.Sin(_t * 2.3) * .010;
        Breath.ScaleY = 1 + breath;
        Breath.ScaleX = 1 - breath * .4;

        // Blick folgt der Maus
        var len = Math.Max(d.Length, 1);
        var reach = Math.Min(1, len / 250) * 8;
        Gaze.X += (d.X / len * reach - Gaze.X) * .18;
        Gaze.Y += (d.Y / len * reach * .7 - Gaze.Y) * .18;

        // Blinzeln, manchmal doppelt
        if (_t > _blinkAt + .13) _blinkAt = _t + (_rnd.NextDouble() < .2 ? .15 : 2 + _rnd.NextDouble() * 4);
        var blink = _t >= _blinkAt;

        Show(LidsHappy, happy);
        Show(LidsClosed, !happy && (Asleep || blink));
        Show(Eyes, !happy && !Asleep && !blink);
        Show(MouthClosed, Asleep);

        // Schwanz: ab und zu wedeln, bei Freude schnell
        double tail;
        if (happy) tail = Math.Sin(_t * 16) * 5 - 1;
        else if (Asleep) tail = Math.Sin(_t * .6) * 1.2;
        else
        {
            if (_t > _nextWag + 2.4) _nextWag = _t + 4 + _rnd.NextDouble() * 7;
            tail = _t > _nextWag ? Math.Sin((_t - _nextWag) * 7.85) * 4 : Math.Sin(_t * .9) * 1.3;
        }
        Tail.Angle += (tail - Tail.Angle) * .4;

        // Hüpfen und Wackeln
        Hop.Y = happy ? -Math.Abs(Math.Sin((_happyUntil - _t) * 6)) * 62 : Hop.Y * .7;
        var wobble = Urgent && !happy && _t % 3 < .9 ? Math.Sin(_t * 22) * 3.2 : 0;
        Tilt.Angle += (wobble - Tilt.Angle) * .5;

        StepToy();
        StepParticles(happy);
    }

    void StepParticles(bool happy)
    {
        for (var i = 0; i < _bits.Length; i++)
        {
            var b = _bits[i];
            if (!happy && !Asleep) { b.Opacity = 0; continue; }
            var speed = happy ? .9 : .32;
            var p = (_t * speed + i / (double)_bits.Length) % 1;
            b.Text = happy ? "♥" : "z";
            b.Foreground = happy ? Brushes.HotPink : Brushes.White;
            b.FontSize = happy ? 44 + i * 6 : 34 + p * 34;
            b.Effect ??= new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 5, ShadowDepth = 0, Color = Color.FromRgb(66, 22, 3), Opacity = .9 };
            b.Opacity = Math.Sin(p * Math.PI);
            Canvas.SetLeft(b, happy ? 30 + i * 115 + Math.Sin(p * 6 + i) * 12 : 345 + p * 70 + Math.Sin(p * 7) * 10);
            Canvas.SetTop(b, happy ? 110 - p * 130 : 90 - p * 130);
        }
    }

    static void Show(UIElement e, bool on)
    {
        var v = on ? Visibility.Visible : Visibility.Collapsed;
        if (e.Visibility != v) e.Visibility = v;
    }
}
