using System.Text.Json.Nodes;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using Android.Runtime;
using Android.Views;
using Android.Webkit;
using Android.Widget;
using Java.Interop;

[assembly: Application(Label = "Otter Buddy", Icon = "@mipmap/ic_launcher", Theme = "@style/Otter", AllowBackup = false, SupportsRtl = true
#if TESTBUILD
    , UsesCleartextTraffic = true
#endif
)]

namespace OtterBuddy.Mobile;

[Activity(MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask, WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.FontScale)]
public sealed class MainActivity : Activity
{
    const string Origin = "https://otter.local/";
    WebView _web = null!;
    CancellationTokenSource? _loop;
    PermissionRequest? _camera;

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        _web = new WebView(this);
        _web.SetBackgroundColor(Android.Graphics.Color.ParseColor("#141210"));
        var s = _web.Settings;
        s.JavaScriptEnabled = true;
        s.AllowFileAccess = s.AllowContentAccess = false;
        s.MediaPlaybackRequiresUserGesture = false;
        s.TextZoom = Math.Clamp((int)(Resources!.Configuration!.FontScale * 100), 85, 130);
        _web.OverScrollMode = OverScrollMode.Never;
        _web.SetWebViewClient(new Pages(this));
        _web.SetWebChromeClient(new Chrome(this));
        _web.AddJavascriptInterface(new Bridge(this), "OtterNative");

        var root = new FrameLayout(this);
        root.AddView(_web, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        root.SetOnApplyWindowInsetsListener(new Insets());
        SetContentView(root);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, new Back(this));

        _web.LoadUrl(Origin + "index.html" + (Host.Welcomed ? "" : "?hallo=1"));
        SyncJob.Schedule(this);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        OpenPage();
    }

    void OpenPage()
    {
        if (Intent?.GetStringExtra("page") is not { } page) return;
        Intent.RemoveExtra("page");
        Js(page == "pomodoro" ? "otterOpen('mehr');go('mehr','pomodoro')" : "otterOpen('heute')");
    }

    protected override void OnResume()
    {
        base.OnResume();
        Host.Changed += Refresh;
        Host.ClearPomodoroNote();
        Refresh();
        _loop = new CancellationTokenSource();
        var stop = _loop.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Host.CheckUpdate(false);
                while (!stop.IsCancellationRequested) { await Host.RunSync(); await Task.Delay(15000, stop); }
            }
            catch (System.OperationCanceledException) { }
        });
    }

    protected override void OnPause()
    {
        base.OnPause();
        _loop?.Cancel();
        Host.Changed -= Refresh;
        _ = Task.Run(() => Host.RunSync());
    }

    void Refresh() => Js("window.otterRefresh&&otterRefresh()");
    void Js(string code) => RunOnUiThread(() => _web.EvaluateJavascript(code, null));

    void GoBack() => _web.EvaluateJavascript("otterBack()", new Result(r => { if (r != "true") MoveTaskToBack(true); }));
#pragma warning disable CA1422   // nur vor Android 13
    public override void OnBackPressed() => GoBack();
#pragma warning restore CA1422

    public override void OnRequestPermissionsResult(int code, string[] permissions, [GeneratedEnum] Permission[] results)
    {
        base.OnRequestPermissionsResult(code, permissions, results);
        if (code == 2 && _camera is { } c)
        {
            if (results is [Permission.Granted]) c.Grant([PermissionRequest.ResourceVideoCapture]); else c.Deny();
            _camera = null;
        }
        Refresh();
    }

    /// <summary>Wünsche der Oberfläche an das Gerät.</summary>
    string Device(string what)
    {
        var package = Android.Net.Uri.Parse("package:" + PackageName);
        void Go(string action, bool withPackage = true)
        {
            try { StartActivity(withPackage ? new Intent(action, package) : new Intent(action)); }
            catch (ActivityNotFoundException) { StartActivity(new Intent(Settings.ActionApplicationDetailsSettings, package)); }
        }
        switch (what)
        {
            case "info":
                return new JsonObject
                {
                    ["version"] = Host.Version, ["update"] = Host.Update, ["exact"] = Host.CanBeExact,
                    ["notify"] = ((NotificationManager)GetSystemService(NotificationService)!).AreNotificationsEnabled(),
                    ["battery"] = ((PowerManager)GetSystemService(PowerService)!).IsIgnoringBatteryOptimizations(PackageName),
                }.ToJsonString();
            case "tick": Host.Plan(); break;
            case "sync": _ = Task.Run(() => Host.RunSync()); break;
            case "checkUpdate": _ = Task.Run(() => Host.CheckUpdate(true)); break;
            case "download": if (Host.UpdateUrl is { } u) StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(u))); break;
            case "welcomed": Host.Welcomed = true; AskNotify(); break;
            case "askNotify": AskNotify(); break;
            case "askExact": if (OperatingSystem.IsAndroidVersionAtLeast(31)) Go(Settings.ActionRequestScheduleExactAlarm); break;
            case "askBattery": Go(Settings.ActionRequestIgnoreBatteryOptimizations); break;
            case "channel": StartActivity(new Intent(Settings.ActionAppNotificationSettings).PutExtra(Settings.ExtraAppPackage, PackageName)); break;
        }
        return "";
    }

    void AskNotify()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) && CheckSelfPermission(Manifest.Permission.PostNotifications) != Permission.Granted
            && (!Host.AskedNotify || ShouldShowRequestPermissionRationale(Manifest.Permission.PostNotifications)))
        {
            Host.AskedNotify = true;
            RequestPermissions([Manifest.Permission.PostNotifications], 1);
        }
        else if (!((NotificationManager)GetSystemService(NotificationService)!).AreNotificationsEnabled())
            StartActivity(new Intent(Settings.ActionAppNotificationSettings).PutExtra(Settings.ExtraAppPackage, PackageName));
    }

    // ---- Verbindungsstücke
    sealed class Bridge(MainActivity a) : Java.Lang.Object
    {
        [JavascriptInterface, Export("call")]
        public string Call(string method, string args) => Host.Call(method, args);

        [JavascriptInterface, Export("device")]
        public string Device(string what, string arg)
        {
            if (what is "info" or "tick") return a.Device(what);
            a.RunOnUiThread(() => a.Device(what));
            return "";
        }
    }

    /// <summary>Liefert nur die mitgelieferten Seiten aus, nichts aus dem Internet.</summary>
    sealed class Pages(MainActivity a) : WebViewClient
    {
        public override WebResourceResponse? ShouldInterceptRequest(WebView? view, IWebResourceRequest? request)
        {
            var name = request?.Url?.LastPathSegment ?? "";
            var type = Path.GetExtension(name) switch { ".html" => "text/html", ".js" => "text/javascript", ".css" => "text/css", ".png" => "image/png", _ => null };
            if (request?.Url?.Host == "otter.local" && type is not null)
                try { return new WebResourceResponse(type, "utf-8", a.Assets!.Open("web/" + name)); }
                catch (Java.IO.IOException) { }
            return new WebResourceResponse("text/plain", "utf-8", 404, "Not found", null, new MemoryStream());
        }
        public override bool ShouldOverrideUrlLoading(WebView? view, IWebResourceRequest? request) => request?.Url?.Host != "otter.local";
        public override void OnPageFinished(WebView? view, string? url) => a.OpenPage();
    }

    sealed class Chrome(MainActivity a) : WebChromeClient
    {
        public override void OnPermissionRequest(PermissionRequest? r)
        {
            if (r is null) return;
            if (r.Origin?.Host != "otter.local" || r.GetResources()?.Contains(PermissionRequest.ResourceVideoCapture) != true) { r.Deny(); return; }
            if (a.CheckSelfPermission(Manifest.Permission.Camera) == Permission.Granted) { r.Grant([PermissionRequest.ResourceVideoCapture]); return; }
            a._camera = r;
            a.RequestPermissions([Manifest.Permission.Camera], 2);
        }
    }

    sealed class Result(Action<string?> done) : Java.Lang.Object, IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value) => done(value?.ToString());
    }

    sealed class Back(MainActivity a) : Java.Lang.Object, Android.Window.IOnBackInvokedCallback
    {
        public void OnBackInvoked() => a.GoBack();
    }

    /// <summary>Hält Abstand zu Statusleiste, Navigationsleiste und Tastatur.</summary>
    sealed class Insets : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets i)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var b = i.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.Ime() | WindowInsets.Type.DisplayCutout());
                v.SetPadding(b.Left, b.Top, b.Right, b.Bottom);
                return WindowInsets.Consumed!;
            }
#pragma warning disable CA1422
            v.SetPadding(i.SystemWindowInsetLeft, i.SystemWindowInsetTop, i.SystemWindowInsetRight, i.SystemWindowInsetBottom);
            return i.ConsumeSystemWindowInsets()!;
#pragma warning restore CA1422
        }
    }
}
