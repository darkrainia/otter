using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OtterBuddy.Core;

namespace OtterBuddy;

/// <summary>Rendert alle Ansichten mit Beispieldaten als PNG. So prüft GitHub Actions jede Version einmal komplett.</summary>
static class Shots
{
    public static async void Run(App app, string dir)
    {
        Directory.CreateDirectory(dir);
        var now = DateTime.Now;
        var s = app.Store;
        s.AddReminder("Wäsche aus der Maschine holen", now.AddMinutes(-12), Repeat.None);
        s.AddReminder("Wasser trinken", now.Date.AddDays(1).AddHours(10), Repeat.Daily);
        s.AddReminder("Zahnarzt anrufen", now.Date.AddDays(2).AddHours(9), Repeat.None);
        foreach (var t in new[] { "Einkaufsliste schreiben", "Paket zur Post bringen", "Rechnung überweisen und Beleg abheften, bevor es wieder liegen bleibt", "Blumen gießen" }) s.AddTodo(t);
        for (var i = 0; i < 7; i++) s.Data.Blocks[now.AddDays(-i).ToString("yyyy-MM-dd")] = new[] { 3, 5, 0, 6, 4, 2, 1 }[i];
        s.SetTodo(s.Data.Todos[3], true);

        void Date(string t, DateTime from, double h, Series r = Series.None, bool all = false, string place = "", string note = "") =>
            s.Data.Appointments.Add(new Appointment { Title = t, Start = from, End = from.AddHours(h), Series = r, AllDay = all, Place = place, Note = note, LeadMinutes = 60 });
        var today = now.Date;
        Date("Zahnarzt", today.AddHours(23), .75, place: "Praxis Dr. Kern, Hauptstr. 12", note: "Versichertenkarte mitnehmen");
        Date("Sportkurs", today.AddDays(-7).AddHours(22), 1.5, Series.Weekly);
        Date("Urlaub", today.AddDays(3), 72, all: true);
        Date("Geburtstag Lea", today.AddDays(-4), 0, Series.Yearly, true);

        app.CreateWindows();
        app.Otter.Left = 900; app.Otter.Top = 420;
        async Task Snap(Window w, string name)
        {
            await app.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            Save(w, Path.Combine(dir, name + ".png"));
        }
        void Steps(int n) { for (var i = 0; i < n; i++) app.Otter.Step(1 / 30.0); }

        Steps(20); await Snap(app.Otter, "otter-wach");
        app.Otter.Celebrate(); Steps(25); await Snap(app.Otter, "otter-froh"); Steps(90);
        app.OpenDice(); for (var i = 0; i < 40; i++) app.Dice!.Step(.033);
        await Snap(app.Dice!, "wuerfelkreis"); app.Dice!.Close();
        foreach (var sides in DieArt.All) { app.Otter.Play(sides, new Point(170, 415)); Steps(50); await Snap(app.Otter, $"otter-d{sides}"); Steps(160); }
        app.Otter.Play(2, new Point(262, 415)); Steps(60); await Snap(app.Otter, "otter-muenze"); Steps(160);
        app.Pomodoro.StartWork(); app.Pomodoro.Skip();
        app.Otter.OnBreak = true; Steps(60); await Snap(app.Otter, "otter-schlaeft");
        app.Pomodoro.StartWork();

        app.Bubble.Say(app.ReminderSpeech(s.Data.Reminders[0]), app.Otter.Figure); await Snap(app.Bubble, "blase-erinnerung");
        app.Bubble.Say(app.OverviewSpeech(), app.Otter.Figure); await Snap(app.Bubble, "blase-tag");
        app.Bubble.Say(app.AppointmentSpeech(s.AppointmentsOn(today)[^1]), app.Otter.Figure); await Snap(app.Bubble, "blase-termin");

        var menu = app.OpenMenu();
        foreach (var id in new[] { "heute", "kalender", "erinnerungen", "todos", "pomodoro", "statistik", "verlauf", "handy", "einstellungen" })
        {
            menu.Open(id);
            await Snap(menu, "menue-" + id);
        }
        app.Sync.Pair(Core.Sync.Pairing.Create("otter-buddy-1a2b3"));
        menu.Open("handy"); await Snap(menu, "menue-handy-regeln");
        await app.Sync.Sync();
        menu.ShowPairingCode(); await Snap(menu, "menue-handy-code");
        Console.WriteLine("PAIRCODE " + app.Sync.Pairing!.Code);
        menu.Open("kalender");
        menu.EditFirstAppointment();
        await Snap(menu, "menue-termin");
        Environment.Exit(0);
    }

    /// <summary>Ersatz für Firebase, damit sich die verbundene Ansicht zeigen lässt.</summary>
    internal sealed class NoCloud : Core.Sync.IRemote
    {
        public Task<(List<Core.Sync.RemoteDoc> Docs, string? Cursor)> Pull(string? cursor, CancellationToken ct) => Task.FromResult((new List<Core.Sync.RemoteDoc>(), cursor));
        public Task<bool> Push(IReadOnlyList<Core.Sync.RemoteDoc> docs, CancellationToken ct) => Task.FromResult(true);
    }

    static void Save(Window w, string file)
    {
        var root = (FrameworkElement)w.Content;
        w.UpdateLayout();
        var size = new Size(w.ActualWidth, w.ActualHeight);
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(new SolidColorBrush(Color.FromRgb(96, 128, 150)), null, new Rect(size));
            var at = root.TranslatePoint(default, w);
            var b = VisualTreeHelper.GetDescendantBounds(root);
            c.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null, new Rect(at.X + b.X, at.Y + b.Y, b.Width, b.Height));
        }
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * 1.5), (int)Math.Ceiling(size.Height * 1.5), 144, 144, PixelFormats.Pbgra32);
        bmp.Render(v);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }
}
