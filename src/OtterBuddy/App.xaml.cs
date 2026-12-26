using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using OtterBuddy.Core;
using OtterBuddy.Core.Sync;

namespace OtterBuddy;

/// <summary>Verbindet Otter, Sprechblase, Menü und Daten.</summary>
public partial class App : Application
{
    readonly string _folder;
    readonly string? _shots;
    readonly EventWaitHandle _wake;
    readonly Queue<Speech> _queue = new();
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _gameWatch = new() { Interval = TimeSpan.FromMilliseconds(200) };
    bool _inGame;
    int _watchCount;
    readonly DispatcherTimer _updates = new() { Interval = TimeSpan.FromHours(6) };
    SoundPlayer? _chime;
    MenuWindow? _menu;
    DiceWindow? _dice;

    internal Store Store { get; }
    internal Pomodoro Pomodoro { get; }
    internal SyncEngine Sync { get; }
    static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    readonly DispatcherTimer _syncTimer = new() { Interval = TimeSpan.FromSeconds(20) };
    /// <summary>Beim Start erst abgleichen, damit nichts klingelt, was am Handy längst bestätigt ist.</summary>
    DateTime _quietUntil;
    internal Updater Updater { get; } = new();
    internal OtterWindow Otter { get; private set; } = null!;
    internal BubbleWindow Bubble { get; private set; } = null!;
    /// <summary>Gilt nur bis zum Beenden, damit nicht tagelang Erinnerungen verschluckt werden.</summary>
    internal bool DoNotDisturb { get; private set; }
    internal string DataFolder => _folder;
    internal event Action? StateChanged;

    public App(string? dataFolder, string? shots, EventWaitHandle wake)
    {
        _shots = shots;
        _wake = wake;
        _folder = dataFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OtterBuddy");
        Store = new Store(Path.Combine(_folder, "daten.json"));
        Pomodoro = new Pomodoro(Store);
        Sync = new SyncEngine(Store, Path.Combine(_folder, "sync.json"), p => _shots is null ? new Firestore(p.Project, p.Vault, Http, SyncHost) : new Shots.NoCloud());
        DispatcherUnhandledException += (_, e) =>
        {
            try
            {
                Directory.CreateDirectory(_folder);
                File.AppendAllText(Path.Combine(_folder, "fehler.log"), $"{DateTime.Now:s} {Updater.CurrentVersion}\n{e.Exception}\n\n");
            }
            catch (IOException) { }
            if (_shots is not null) { Console.Error.WriteLine(e.Exception); Environment.Exit(1); }
            e.Handled = true;
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (_shots is not null) { Shots.Run(this, _shots); return; }

        CreateWindows();
        Restore();
        if (Updater.Installed) Native.SetAutostart(Store.Settings.Autostart);

        _clock.Tick += (_, _) => Tick();
        _clock.Start();
        _syncTimer.Tick += (_, _) => RunSync();
        Store.Changed += () => { if (Sync.Paired && Sync.Collect()) SyncSoon(1.5); };
        if (Sync.Paired) _quietUntil = DateTime.Now.AddSeconds(8);
        SyncSoon(0);
        _gameWatch.Tick += (_, _) => WatchGame();
        _gameWatch.Start();
        _updates.Tick += (_, _) => CheckUpdates();
        _updates.Start();
        CheckUpdates();

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        ThreadPool.RegisterWaitForSingleObject(_wake, (_, _) => Dispatcher.BeginInvoke(() =>
        {
            KeepOnScreen();
            Otter.Celebrate();
        }), null, Timeout.Infinite, false);

        if (Store.RecoveredFrom is { } broken)
            Say(new Speech("Oh je!", $"Meine Datendatei war beschädigt. Ich habe sie gesichert und fange neu an:\n{Path.GetFileName(broken)}", []));
        else if (!Store.Settings.Welcomed)
        {
            Store.Settings.Welcomed = true;
            Store.Save();
            Otter.Celebrate();
            Say(new Speech("Hallo! Ich wohne jetzt hier.", "Linksklick zeigt dir deinen Tag, Rechtsklick öffnet das Menü. Ziehen kannst du mich auch. Und drück mal meine Pfoten!",
                [new("Menü öffnen", () => OpenMenu(), true)]));
        }
    }

    internal void CreateWindows()
    {
        Otter = new OtterWindow();
        Otter.SetSize(Store.Settings.OtterWidth);
        Otter.Show();
        Bubble = new BubbleWindow();
        Otter.Clicked += Overview;
        Otter.Played += OnPlayed;
        Otter.DiceRequested += ToggleDice;
        Otter.DragStarted += () => _dice?.Close();
        Otter.MenuRequested += ToggleMenu;
        Otter.Dropped += () => { KeepOnScreen(); Follow(); };
        Otter.LocationChanged += (_, _) => { if (Bubble.IsVisible) Bubble.MoveTo(Otter.Figure); };
        Store.Changed += Refresh;
        Pomodoro.Changed += Refresh;
        Pomodoro.Finished += OnPhaseFinished;
        Refresh();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        base.OnExit(e);
    }

    internal void Quit()
    {
        Updater.ApplyOnExit();
        Shutdown();
    }

    // ---- Position
    void OnDisplayChanged(object? s, EventArgs e) => Dispatcher.BeginInvoke(() => { KeepOnScreen(); Follow(); });

    void Restore()
    {
        Otter.UpdateLayout();
        var a = Native.WorkArea(Otter, new Point(SystemParameters.WorkArea.Right - 1, SystemParameters.WorkArea.Bottom - 1));
        Otter.Left = Store.Settings.X ?? a.Right - Otter.ActualWidth - 24;
        Otter.Top = Store.Settings.Y ?? a.Bottom - Otter.ActualHeight - 4;
        KeepOnScreen();
    }

    void KeepOnScreen()
    {
        Otter.UpdateLayout();
        var f = Otter.Figure;
        var a = Native.WorkArea(Otter, new Point(f.X + f.Width / 2, f.Y + f.Height / 2));
        Otter.Left += Math.Clamp(f.X, a.Left, Math.Max(a.Left, a.Right - f.Width)) - f.X;
        Otter.Top += Math.Clamp(f.Y, a.Top, Math.Max(a.Top, a.Bottom - f.Height)) - f.Y;
        if (Store.Settings.X == Otter.Left && Store.Settings.Y == Otter.Top) return;
        Store.Settings.X = Otter.Left;
        Store.Settings.Y = Otter.Top;
        Store.Save();
    }

    void Follow() => _menu?.PlaceNextTo(Otter.Figure);

    internal void Resize(int width)
    {
        var f = Otter.Figure;
        Store.Settings.OtterWidth = width;
        Otter.SetSize(width);
        Otter.UpdateLayout();
        var n = Otter.Figure;   // Füße bleiben stehen
        Otter.Left += f.X + f.Width / 2 - n.X - n.Width / 2;
        Otter.Top += f.Bottom - n.Bottom;
        KeepOnScreen();
        Store.Save();
    }

    // ---- Abgleich
    internal static string SyncHost { get; set; } = "https://firestore.googleapis.com";

    /// <summary>In so vielen Sekunden abgleichen, danach wieder im normalen Takt.</summary>
    internal void SyncSoon(double seconds)
    {
        _syncTimer.Stop();
        if (seconds <= 0) { RunSync(); return; }
        _syncTimer.Interval = TimeSpan.FromSeconds(seconds);
        _syncTimer.Start();
    }

    async void RunSync()
    {
        _syncTimer.Stop();
        if (!Sync.Paired) return;
        await Sync.Sync();
        _quietUntil = default;
        _syncTimer.Interval = TimeSpan.FromSeconds(Sync.Error?.Problem == SyncProblem.Quota ? 1800 : Sync.Error is null ? 20 : 60);
        _syncTimer.Start();
    }

    // ---- Takt
    void Tick()
    {
        Pomodoro.Tick();
        Bubble.Tick();

        // Offene Meldungen; der Schlüssel erkennt, ob die Sprechblase noch zu einer davon gehört.
        var due = DoNotDisturb || DateTime.Now < _quietUntil ? [] : Store.Alerts();
        Otter.Urgent = due.Count > 0;
        var showing = Bubble.Current?.Tag is Guid;
        if (showing && due.All(d => !d.Id.Equals(Bubble.Current!.Tag))) { Bubble.Dismiss(); showing = false; }

        if (due.Count > 0 && !showing)
        {
            Chime();
            Say(due[0].Reminder is { } r ? ReminderSpeech(r) : AppointmentSpeech(due[0].Occurrence!));
        }
        else if (due.Count == 0 && Bubble.Current is null && _queue.TryDequeue(out var next)) Say(next);

        RefreshBadge();
        _menu?.Tick();
    }

    internal Speech AppointmentSpeech(Occurrence o)
    {
        var now = DateTime.Now;
        var a = o.Item;
        var min = (int)Math.Ceiling((o.Start - now).TotalMinutes);
        var when = a.AllDay ? $"{Ui.Day(o.Start)}, ganztägig"
            : min <= 0 ? $"Hat um {o.Start:HH:mm} begonnen."
            : min < 60 ? $"In {Ui.Count(min, "Minute", "Minuten")}, um {o.Start:HH:mm}."
            : min == 60 ? $"In einer Stunde, um {o.Start:HH:mm}." : Ui.When(o.Start);
        if (a.Place.Length > 0) when += $"\n{a.Place}";
        var buttons = new List<BubbleButton> { new("Alles klar", () => Store.ConfirmAppointment(o), true), new("10 Min.", () => Store.SnoozeAppointment(a, DateTime.Now.AddMinutes(10))) };
        if (o.Anchor > now.AddMinutes(10)) buttons.Add(new("Zum Beginn", () => Store.SnoozeAppointment(a, o.Anchor)));
        return new Speech(a.Title, char.ToUpper(when[0]) + when[1..], [.. buttons], a.Id, CanClose: false);
    }

    /// <summary>Ansicht neu zeichnen, ohne dass sich Daten geändert haben.</summary>
    internal void Touch() => StateChanged?.Invoke();

    internal Speech ReminderSpeech(Reminder r)
    {
        var late = DateTime.Now - r.NextAt;
        var when = late < TimeSpan.FromMinutes(2) ? "Jetzt ist es so weit." : $"War fällig: {Ui.When(r.Due)}";
        return new Speech(r.Text, when,
        [
            new("Erledigt", () => { Otter.Celebrate(); Store.CompleteReminder(r); }, true),
            new("5 Min.", () => Store.Snooze(r, 5)),
            new("10 Min.", () => Store.Snooze(r, 10)),
        ], r.Id, CanClose: false);
    }

    void OnPhaseFinished(Phase done)
    {
        Chime();
        if (done == Phase.Work)
        {
            Otter.Celebrate();
            var min = (int)Pomodoro.Total.TotalMinutes;
            var isLong = Pomodoro.Phase == Phase.LongBreak;
            Enqueue(new Speech("Block geschafft!", $"{(isLong ? "Lange Pause" : "Pause")}: {min} Minuten. Ich mach ein Nickerchen.",
                [new("Weiterarbeiten", Pomodoro.StartWork)], Seconds: 20));
        }
        else
            Enqueue(new Speech("Pause vorbei", "Bereit für den nächsten Block?",
                [new("Los geht's", Pomodoro.StartWork, true), new("Schluss für heute", Pomodoro.Stop)]));
    }

    void Enqueue(Speech s)
    {
        if (Bubble.Current?.Tag is Guid) _queue.Enqueue(s); else Say(s);
    }

    void Say(Speech s) => Bubble.Say(s, Otter.Figure);

    void Overview()
    {
        _dice?.Close();
        if (Bubble.Current?.Tag is Guid) return;            // offene Erinnerung nicht verdecken
        if (Bubble.Current?.Tag is "tag") { Bubble.Dismiss(); return; }
        Say(OverviewSpeech());
    }

    internal Speech OverviewSpeech()
    {
        var now = DateTime.Now;
        var today = Store.Data.Reminders.Where(r => r.NextAt.Date <= now.Date).OrderBy(r => r.NextAt).ToList();
        var open = Store.Data.Todos.Where(t => !t.Done).ToList();
        var lines = new List<string>();
        var dates = Store.AppointmentsOn(now).Where(o => o.Over > now).ToList();
        var plan = dates.Select(o => (At: o.Item.AllDay ? now.Date : o.Start, Text: $"{(o.Item.AllDay ? "Ganztägig" : o.Start.Date < now.Date ? "Läuft" : $"{o.Start:HH:mm}")}  {o.Item.Title}"))
            .Concat(today.Select(r => (At: r.NextAt, Text: $"{r.NextAt:HH:mm}  {r.Text}"))).OrderBy(x => x.At).Select(x => x.Text).ToList();
        lines.AddRange(plan.Take(5));
        if (plan.Count > 5) lines.Add($"und {plan.Count - 5} weitere");
        if (dates.Count == 0 && today.Count == 0 && open.Count == 0) lines.Add("Heute steht nichts an.");
        if (open.Count > 0) lines.Add($"{Ui.Count(open.Count, "Todo", "Todos")} offen, zuerst: {open[0].Text}");
        var blocks = Store.BlocksOn(now);
        if (blocks > 0) lines.Add($"{Ui.Count(blocks, "Pomodoro-Block", "Pomodoro-Blöcke")} geschafft");
        return new Speech("Dein Tag", string.Join("\n", lines), [new("Menü öffnen", () => OpenMenu(), true)], "tag", 15);
    }

    // ---- Spiele
    /// <summary>Im Spiel bleibt der Otter vorne, lässt die Maus aber durch. So taucht über ihm kein Mauszeiger auf.</summary>
    void WatchGame()
    {
        var full = Native.FullscreenAppOver(Otter);
        var inGame = full || Native.CursorHidden();
        Native.SetClickThrough(Otter, inGame);
        Native.SetClickThrough(Bubble, inGame);
        if (full) _dice?.Close();
        if (full != _inGame)
        {
            _inGame = full;
            // Das offene Menü macht im Spiel Platz und kommt danach unverändert zurück.
            if (full) _menu?.Hide();
            else if (_menu is not null) { _menu.ShowActivated = false; _menu.Show(); }
        }
        if (full && _watchCount++ % 10 == 0) { Native.BringToFront(Otter); Native.BringToFront(Bubble); }
    }

    // ---- Pfoten
    void ToggleDice(Point paw)
    {
        if (_dice is not null) { _dice.Close(); return; }
        if (Bubble.Current?.Tag is "tag" or "wurf") Bubble.Dismiss();
        var f = Otter.Figure;
        _dice = new DiceWindow(f, paw, Native.WorkArea(Otter, new Point(f.X + f.Width / 2, f.Y + f.Height / 2)));
        _dice.Closed += (_, _) => _dice = null;
        _dice.Picked += (sides, at) => { _dice?.Close(); Otter.Roll(sides, at); };
        _dice.Show();
    }

    internal DiceWindow? Dice => _dice;
    internal void OpenDice() { if (_dice is null) ToggleDice(new Point(Otter.Figure.X + 50, Otter.Figure.Y + 130)); }

    void OnPlayed(int sides, int result)
    {
        void Again() => Otter.Play(sides, new Point(sides == 2 ? 262 : 170, 415));
        var (head, body) = (sides, result) switch
        {
            (2, 1) => ("Kopf!", ""),
            (2, _) => ("Zahl!", ""),
            (20, 20) => ("Natürliche 20!", "Kritischer Erfolg."),
            (20, 1) => ("Eine 1 …", "Kritischer Patzer. Das war bestimmt der Würfel."),
            _ => ($"Du würfelst eine {result}", $"mit dem D{sides}"),
        };
        if ((sides, result) is (20, 20) or (100, 100)) Otter.Celebrate();
        // Wichtige Meldungen nicht verdecken
        if (Bubble.Current is null or { Tag: "wurf" or "tag" } or { Buttons.Length: 0 })
            Say(new Speech(head, body, [new("Nochmal", Again)], "wurf", 7));
    }

    // ---- Schalter
    internal void SetDoNotDisturb(bool on)
    {
        DoNotDisturb = on;
        Pomodoro.Suspend(on);
        if (on) Bubble.Dismiss();
        Refresh();
    }

    internal void Chime()
    {
        if (!Store.Settings.Sound) return;
        try
        {
            _chime ??= new SoundPlayer(GetResourceStream(new Uri("pack://application:,,,/Assets/chime.wav")).Stream);
            _chime.Play();
        }
        catch (InvalidOperationException) { }
    }

    void Refresh()
    {
        Otter.OnBreak = Pomodoro.Running && Pomodoro.Phase is Phase.ShortBreak or Phase.LongBreak;
        RefreshBadge();
        StateChanged?.Invoke();
    }

    void RefreshBadge()
    {
        var time = Pomodoro.Phase == Phase.Idle ? null : Ui.Clock(Pomodoro.Left);
        if (DoNotDisturb) Otter.SetBadge(Glyphs.Moon, time);
        else if (time is null) Otter.SetBadge(null, null);
        else Otter.SetBadge(Pomodoro.Paused ? Glyphs.Pause : Pomodoro.Phase == Phase.Work ? Glyphs.Timer : Glyphs.Coffee, time);
    }

    // ---- Menü
    void ToggleMenu() { if (_menu is null) OpenMenu(); else _menu.Close(); }

    internal MenuWindow OpenMenu(string? module = null)
    {
        if (_menu is null)
        {
            if (Bubble.Current?.Tag is "tag") Bubble.Dismiss();
            Otter.StayAwake = true;
            _menu = new MenuWindow(this);
            _menu.Closed += (_, _) => { _menu = null; Otter.StayAwake = false; };
            _menu.Show();
            _menu.PlaceNextTo(Otter.Figure);
            _menu.Activate();
        }
        if (module is not null) _menu.Open(module);
        return _menu;
    }

    // ---- Updates
    internal async void CheckUpdates()
    {
        if (await Updater.Check())
            Enqueue(new Speech("Ich habe etwas gelernt!", $"Version {Updater.ReadyVersion} ist fertig geladen.",
                [new("Jetzt neu starten", Updater.RestartNow, true), new("Später", () => { })]));
    }
}
