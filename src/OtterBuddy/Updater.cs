using System.IO;
using Velopack;
using Velopack.Sources;

namespace OtterBuddy;

/// <summary>Sucht neue Versionen in den GitHub-Releases und lädt sie im Hintergrund.</summary>
sealed class Updater
{
    const string Repo = "https://github.com/darkrainia/otter";
    /// <summary>Lokaler Ordner statt GitHub, nur für den Update-Test im Build.</summary>
    public static string? LocalFeed { get; set; }
    readonly UpdateManager _mgr = new(LocalFeed is null ? new GithubSource(Repo, null, false) : new SimpleFileSource(new DirectoryInfo(LocalFeed)));
    UpdateInfo? _ready;

    public bool Installed => _mgr.IsInstalled;
    public string? ReadyVersion => _ready?.TargetFullRelease.Version.ToString();
    public string Status { get; private set; } = "";
    public event Action? Changed;

    public static string CurrentVersion => typeof(Updater).Assembly.GetName().Version?.ToString(3) ?? "?";

    /// <returns>true, wenn dabei eine neue Version fertig geladen wurde.</returns>
    public async Task<bool> Check()
    {
        if (!Installed) { Set("Updates gibt es nur in der installierten App."); return false; }
        if (_ready is not null) return false;
        try
        {
            Set("Suche nach Updates …");
            var info = await _mgr.CheckForUpdatesAsync();
            if (info is null) { Set("Du hast die neueste Version."); return false; }
            Set($"Version {info.TargetFullRelease.Version} wird geladen …");
            await _mgr.DownloadUpdatesAsync(info);
            _ready = info;
            Set($"Version {ReadyVersion} ist bereit.");
            return true;
        }
        catch (Exception)
        {
            Set("Die Update-Quelle ist gerade nicht erreichbar.");
            return false;
        }
    }

    public void RestartNow() { if (_ready is not null) _mgr.ApplyUpdatesAndRestart(_ready.TargetFullRelease); }
    /// <summary>Beim Beenden: Update still einspielen, damit der nächste Start aktuell ist.</summary>
    public void ApplyOnExit() { if (_ready is not null) _mgr.WaitExitThenApplyUpdates(_ready.TargetFullRelease, true, false); }

    void Set(string s) { Status = s; Changed?.Invoke(); }
}
