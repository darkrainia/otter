using System.Windows;
using Velopack;

namespace OtterBuddy;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Muss ganz am Anfang stehen: behandelt Installation, Update und Deinstallation.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => Native.SetAutostart(false))
            .Run();

        string? Arg(string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        var data = Arg("--data");       // eigener Datenordner, z. B. zum Ausprobieren
        var shots = Arg("--shots");     // rendert alle Ansichten als PNG (für GitHub Actions)

        using var single = new Mutex(true, "OtterBuddy.Single" + data?.GetHashCode(), out var first);
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "OtterBuddy.Wake");
        if (!first && shots is null)
        {
            wake.Set();                 // läuft schon: der vorhandene Otter meldet sich
            return;
        }

        if (Arg("--sync-host") is { } syncHost) App.SyncHost = syncHost;   // Firestore-Emulator im Build
        Updater.LocalFeed = Arg("--feed");
        var app = new App(data, shots, wake);
        app.InitializeComponent();
        app.Run();
    }
}
