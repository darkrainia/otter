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
            DragMove();
            Dropped?.Invoke();
        };
        Box.MouseLeftButtonUp += (_, _) =>
        {
            Box.ReleaseMouseCapture();
            if (!_pressed) return;
            _pressed = false;
            Touch();
            Clicked?.Invoke();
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
