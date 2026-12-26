using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OtterBuddy.Core;
using OtterBuddy.Modules;

namespace OtterBuddy;

/// <summary>Menü im Aufbau des ag_admin-Panels: Module links, Inhalt rechts, Schalter oben.</summary>
public partial class MenuWindow : Window
{
    readonly App _app;
    readonly Module[] _modules;
    readonly Dictionary<Module, (RadioButton Button, TextBlock Badge, Border Pill)> _items = [];
    Button _dnd = null!, _sound = null!;
    Module? _current;

    internal MenuWindow(App app)
    {
        InitializeComponent();
        _app = app;
        // Neues Modul? Klasse von Module ableiten und hier eintragen.
        _modules = [new TodayModule(app), new CalendarModule(app), new RemindersModule(app), new TodosModule(app), new PomodoroModule(app),
                    new StatsModule(app), new HistoryModule(app), new PhoneModule(app), new SettingsModule(app)];
        foreach (var m in _modules) AddItem(m);

        _dnd = Ui.IconBtn(Glyphs.Moon, "", () => app.SetDoNotDisturb(!app.DoNotDisturb));
        _sound = Ui.IconBtn(Glyphs.Sound, "", () =>
        {
            app.Store.Settings.Sound = !app.Store.Settings.Sound;
            app.Store.Save();
            app.Chime();
        });
        foreach (var b in new[] { _dnd, _sound }) { b.Margin = new Thickness(0, 0, 6, 0); Actions.Children.Add(b); }
        Actions.Children.Add(Ui.IconBtn(Glyphs.Close, "Schließen (Esc)", Close));

        QuitBtn.Click += (_, _) => app.Quit();
        Header.MouseLeftButtonDown += (_, _) => DragMove();
        Brand.MouseLeftButtonDown += (_, _) => DragMove();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        SourceInitialized += (_, _) => Native.MakeOverlay(this, false);

        app.StateChanged += RefreshAll;
        app.Updater.Changed += RefreshAll;
        app.Sync.StatusChanged += RefreshAll;
        Closed += (_, _) => { app.StateChanged -= RefreshAll; app.Updater.Changed -= RefreshAll; app.Sync.StatusChanged -= RefreshAll; };
        Open("heute");
    }

    void AddItem(Module m)
    {
        var badge = Ui.Text("", 11, "Text2", true);
        var pill = new Border { Child = badge, Background = Ui.B("FillHover"), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 1), VerticalAlignment = VerticalAlignment.Center };
        var icon = new Border
        {
            Child = Ui.Glyph(m.Glyph, 13, "Text"), Width = 26, Height = 26, CornerRadius = new CornerRadius(6),
            Background = Ui.B("Fill"), BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(1),
        };
        var b = new RadioButton { Style = Ui.Res<Style>("ModuleItem"), Content = Ui.Bar(icon, Ui.Text(m.Title, 13, "Text", true), pill, 9) };
        System.Windows.Automation.AutomationProperties.SetName(b, m.Title);
        b.Checked += (_, _) => Select(m);
        _items[m] = (b, badge, pill);
        Items.Children.Add(b);
    }

    internal void Open(string id) => _items[_modules.First(m => m.Id == id)].Button.IsChecked = true;

    internal void ShowPairingCode() => _modules.OfType<PhoneModule>().First().Reveal();
    internal void EditFirstAppointment() => _modules.OfType<CalendarModule>().First().EditFirst();

    void Select(Module m)
    {
        _current = m;
        Heading.Text = m.Title;
        Sub.Text = m.Sub;
        Pane.Content = m.Open();
        Scroll.ScrollToTop();
        RefreshAll();
        Dispatcher.BeginInvoke(m.Focus, System.Windows.Threading.DispatcherPriority.Input);
    }

    void RefreshAll()
    {
        foreach (var (m, (_, badge, pill)) in _items)
        {
            badge.Text = m.Badge ?? "";
            pill.Visibility = m.Badge is null ? Visibility.Collapsed : Visibility.Visible;
        }
        Mark(_dnd, _app.DoNotDisturb, Glyphs.Moon, _app.DoNotDisturb ? "Nicht stören ist an" : "Nicht stören: Erinnerungen und Pomodoro anhalten");
        var s = _app.Store.Settings.Sound;
        Mark(_sound, false, s ? Glyphs.Sound : Glyphs.Mute, s ? "Ton ausschalten" : "Ton einschalten");
        Mood.Text = _app.DoNotDisturb ? "ist mucksmäuschenstill" : _app.Pomodoro.Phase switch
        {
            Phase.Work => "arbeitet mit dir",
            Phase.ShortBreak or Phase.LongBreak => "macht Pause",
            _ => "passt auf",
        };
        _current?.Refresh();
    }

    static void Mark(Button b, bool on, string glyph, string tip)
    {
        b.Content = glyph;
        b.ToolTip = tip;
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Background = on ? Ui.B("AccentSoft") : System.Windows.Media.Brushes.Transparent;
        b.BorderBrush = on ? Ui.B("AccentRim") : Ui.B("Line");
        b.Foreground = Ui.B(on ? "AccentText" : "Text2");
    }

    internal void Tick() => _current?.Tick();

    /// <summary>Neben dem Otter, auf der Seite mit mehr Platz.</summary>
    internal void PlaceNextTo(Rect otter)
    {
        var a = Native.WorkArea(this, new Point(otter.X + otter.Width / 2, otter.Y + otter.Height / 2));
        const double gap = 12;
        var x = otter.X - a.Left >= a.Right - otter.Right ? otter.X - gap - Width : otter.Right + gap;
        Left = Math.Clamp(x, a.Left + 6, Math.Max(a.Left + 6, a.Right - Width - 6));
        Top = Math.Clamp(otter.Bottom - Height, a.Top + 6, Math.Max(a.Top + 6, a.Bottom - Height - 6));
    }
}
