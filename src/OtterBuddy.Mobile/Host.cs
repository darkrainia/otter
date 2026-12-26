using System.Text.Json.Nodes;
using Android.App;
using Android.Content;
using Android.Media;
using OtterBuddy.Core;
using OtterBuddy.Core.Mobile;
using OtterBuddy.Core.Sync;
using Application = Android.App.Application;

namespace OtterBuddy.Mobile;

/// <summary>Hält Daten, Wecker, Benachrichtigungen und Abgleich zusammen, ob die App offen ist oder nicht.</summary>
static class Host
{
#if TESTBUILD
    const string SyncHost = "http://10.0.2.2:8080";     // Firestore-Emulator im Build
#else
    const string SyncHost = "https://firestore.googleapis.com";
#endif
    public const string AlertChannel = "erinnerungen", PomodoroChannel = "pomodoro";
    const int PomodoroNote = 7;
    static readonly HashSet<string> ReadOnly = ["state", "range", "quickPreview"];
    static readonly object Gate = new();
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static readonly Store Store;
    static readonly Pomodoro Pomodoro;
    static readonly MobileApi Api;
    static CancellationTokenSource? _soon;

    public static SyncEngine Sync { get; }
    public static string? Update { get; private set; }
    static string? _updateUrl;
    /// <summary>Etwas hat sich ohne Zutun der Oberfläche geändert.</summary>
    public static event Action? Changed;

    static Context Ctx => Application.Context;
    static ISharedPreferences Prefs => Ctx.GetSharedPreferences("otter", FileCreationMode.Private)!;
    static NotificationManager Notes => (NotificationManager)Ctx.GetSystemService(Context.NotificationService)!;
    static AlarmManager Alarms => (AlarmManager)Ctx.GetSystemService(Context.AlarmService)!;

    static Host()
    {
        var dir = Ctx.FilesDir!.AbsolutePath;
        Store = new Store(Path.Combine(dir, "daten.json"));
        Sync = new SyncEngine(Store, Path.Combine(dir, "sync.json"), p => new Firestore(p.Project, p.Vault, Http, SyncHost), a => { lock (Gate) a(); });
        Pomodoro = new Pomodoro(Store, null, true);
        Pomodoro.Restore(Prefs.GetString("pomodoro", null));
        Pomodoro.Finished += PomodoroDone;
        Api = new MobileApi(Store, Pomodoro, Sync);
        Channels();
    }

    static void Channels()
    {
        var sound = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Notification)!.SetContentType(AudioContentType.Sonification)!.Build();
        var chime = Android.Net.Uri.Parse($"android.resource://{Ctx.PackageName}/{Resource.Raw.chime}");
        foreach (var (id, name, text) in new[] { (AlertChannel, "Erinnerungen und Termine", "Wenn etwas ansteht"), (PomodoroChannel, "Pomodoro", "Wenn ein Block oder eine Pause vorbei ist") })
        {
            var c = new NotificationChannel(id, name, NotificationImportance.High) { Description = text };
            c.SetSound(chime, sound);
            c.EnableVibration(true);
            Notes.CreateNotificationChannel(c);
        }
    }

    // ---- Aufrufe
    public static string Call(string method, string args)
    {
        string r;
        lock (Gate)
        {
            Pomodoro.Tick();
            r = Api.Call(method, args);
        }
        if (!ReadOnly.Contains(method)) { Plan(); SyncSoon(); }
        return r;
    }

    // ---- Wecker und Benachrichtigungen
    /// <summary>Zeigt Fälliges, räumt Erledigtes weg und stellt den nächsten Wecker.</summary>
    public static void Plan()
    {
        lock (Gate)
        {
            Pomodoro.Tick();
            Prefs.Edit()!.PutString("pomodoro", Pomodoro.Snapshot())!.Apply();
            var now = DateTime.Now;
            var alerts = Store.Alerts();
            var shown = new HashSet<string>(Prefs.GetStringSet("shown", null) ?? []);
            foreach (var old in shown.Where(k => alerts.All(a => a.Key != k)).ToList())
            {
                shown.Remove(old);
                var id = old.Split(':')[1];
                if (alerts.All(a => a.Id.ToString() != id)) Notes.Cancel(id, 1);
            }
            foreach (var a in alerts) if (shown.Add(a.Key)) Show(a, now);
            Prefs.Edit()!.PutStringSet("shown", shown)!.Apply();

            var next = new[] { Store.NextAlertAt(), Pomodoro.EndsAt }.Where(t => t is not null).Min();
            // Solange etwas klingelt, öfter nachsehen, ob es am PC schon bestätigt wurde.
            if (Sync.Paired && alerts.Any(a => now - a.At < TimeSpan.FromMinutes(20)) && !(next < now.AddMinutes(2))) next = now.AddMinutes(2);
            var intent = PendingIntent.GetBroadcast(Ctx, 1, new Intent(Ctx, typeof(AlarmReceiver)), PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
            if (next is not { } at) { Alarms.Cancel(intent); return; }
            var ms = new DateTimeOffset(at).ToUnixTimeMilliseconds() + 200;
            if (CanBeExact) Alarms.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, ms, intent);
            else Alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, ms, intent);
        }
    }

    public static bool CanBeExact => !OperatingSystem.IsAndroidVersionAtLeast(31) || Alarms.CanScheduleExactAlarms();

    static PendingIntent OpenApp(string page) => PendingIntent.GetActivity(Ctx, page.GetHashCode(),
        new Intent(Ctx, typeof(MainActivity)).SetAction("open." + page).PutExtra("page", page).SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop), PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;

    static Notification.Builder Note(string channel, string title, string text, string page) => new Notification.Builder(Ctx, channel)
        .SetSmallIcon(Resource.Drawable.ic_stat)!.SetColor(unchecked((int)0xFFAE6D54))!.SetContentTitle(title)!.SetContentText(text)!
        .SetStyle(new Notification.BigTextStyle().BigText(text))!.SetContentIntent(OpenApp(page))!.SetShowWhen(true)!;

    static Notification.Action Button(string text, string method, JsonObject args)
    {
        var json = args.ToJsonString();
        var i = new Intent(Ctx, typeof(ActionReceiver)).SetAction($"{method}.{json}").PutExtra("method", method).PutExtra("args", json);
        return new Notification.Action.Builder(null, text, PendingIntent.GetBroadcast(Ctx, 0, i, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)).Build()!;
    }

    static void Show(Store.Alert a, DateTime now)
    {
        var (title, body) = MobileApi.Describe(a, now);
        var id = a.Id.ToString();
        var n = Note(AlertChannel, title, body, "heute").SetCategory(Notification.CategoryReminder)!;
        if (a.Occurrence is { } o)
        {
            n.AddAction(Button("Alles klar", "appointmentConfirm", new() { ["id"] = id, ["start"] = o.Start.ToString("yyyy-MM-ddTHH:mm") }));
            n.AddAction(Button("10 Min.", "appointmentSnooze", new() { ["id"] = id, ["minutes"] = 10 }));
        }
        else
        {
            n.AddAction(Button("Erledigt", "reminderDone", new() { ["id"] = id }));
            foreach (var m in new[] { 5, 10 }) n.AddAction(Button($"{m} Min.", "reminderSnooze", new() { ["id"] = id, ["minutes"] = m }));
        }
        Notes.Notify(id, 1, n.Build());
    }

    static void PomodoroDone(Phase done)
    {
        var min = (int)Pomodoro.Total.TotalMinutes;
        var n = done == Phase.Work
            ? Note(PomodoroChannel, "Block geschafft!", $"{(Pomodoro.Phase == Phase.LongBreak ? "Lange Pause" : "Pause")}: {min} Minuten. Ich mach ein Nickerchen.", "pomodoro")
            : Note(PomodoroChannel, "Pause vorbei", "Bereit für den nächsten Block?", "pomodoro");
        n.AddAction(Button(done == Phase.Work ? "Weiterarbeiten" : "Los geht's", "pomodoro", new() { ["do"] = "start" }));
        Notes.Notify(PomodoroNote, n.SetAutoCancel(true)!.Build());
    }
    public static void ClearPomodoroNote() => Notes.Cancel(PomodoroNote);
    /// <summary>Nach einem Neustart sind alle Benachrichtigungen weg und müssen neu erscheinen.</summary>
    public static void ForgetShown() => Prefs.Edit()!.Remove("shown")!.Commit();

    // ---- Abgleich
    public static async Task RunSync(int seconds = 20)
    {
        if (Sync.Paired)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
            try { await Sync.Sync(limit.Token).ConfigureAwait(false); }
            catch (System.OperationCanceledException) { }
        }
        Plan();
        Changed?.Invoke();
    }

    static void SyncSoon()
    {
        if (!Sync.Paired) return;
        _soon?.Cancel();
        var c = _soon = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(1200, c.Token); } catch (System.OperationCanceledException) { return; }
            await RunSync();
        });
    }

    // ---- Updates
    public static string Version => Ctx.PackageManager!.GetPackageInfo(Ctx.PackageName!, 0)!.VersionName!;
    public static string? UpdateUrl => _updateUrl;

    public static async Task CheckUpdate(bool force)
    {
        var last = Prefs.GetLong("updateCheck", 0);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!force && now - last < 12 * 3600) return;
        try
        {
            using var q = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/darkrainia/otter/releases/latest");
            q.Headers.UserAgent.ParseAdd("OtterBuddy");
            using var r = await Http.SendAsync(q);
            if (!r.IsSuccessStatusCode) return;
            var j = JsonNode.Parse(await r.Content.ReadAsStringAsync())!;
            var apk = j["assets"]!.AsArray().FirstOrDefault(a => ((string)a!["name"]!).EndsWith(".apk"));
            if (apk is not null && System.Version.TryParse(((string)j["tag_name"]!).TrimStart('v'), out var v) && v > System.Version.Parse(Version))
                (Update, _updateUrl) = (v.ToString(), (string)apk["browser_download_url"]!);
            Prefs.Edit()!.PutLong("updateCheck", now)!.Apply();
        }
        catch (Exception e) when (e is HttpRequestException or System.OperationCanceledException or System.Text.Json.JsonException) { }
        Changed?.Invoke();
    }

    public static bool AskedNotify
    {
        get => Prefs.GetBoolean("askedNotify", false);
        set => Prefs.Edit()!.PutBoolean("askedNotify", value)!.Apply();
    }

    public static bool Welcomed
    {
        get => Prefs.GetBoolean("welcomed", false);
        set => Prefs.Edit()!.PutBoolean("welcomed", value)!.Apply();
    }
}
