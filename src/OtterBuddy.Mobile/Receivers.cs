using Android.App;
using Android.App.Job;
using Android.Content;

namespace OtterBuddy.Mobile;

static class Background
{
    /// <summary>Lässt einen Empfänger kurz weiterarbeiten, ohne die Oberfläche zu blockieren.</summary>
    public static void Work(this BroadcastReceiver r, Func<Task> work)
    {
        var pending = r.GoAsync();
        _ = Task.Run(async () =>
        {
            try { await work(); }
            catch (Exception e) { Android.Util.Log.Error("Otter", e.ToString()); }
            finally { pending?.Finish(); }
        });
    }
}

/// <summary>Der Wecker: erst kurz abgleichen (vielleicht ist es am PC schon bestätigt), dann klingeln.</summary>
[BroadcastReceiver(Exported = false)]
public sealed class AlarmReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) => this.Work(() => Host.RunSync(5));
}

/// <summary>Knöpfe in der Benachrichtigung.</summary>
[BroadcastReceiver(Exported = false)]
public sealed class ActionReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent?.GetStringExtra("method") is not { } method) return;
        this.Work(() =>
        {
            Host.Call(method, intent.GetStringExtra("args") ?? "");
            if (method == "pomodoro") Host.ClearPomodoroNote();
            return Host.RunSync(8);
        });
    }
}

/// <summary>Nach Neustart, Update oder Zeitumstellung sind alle Wecker weg und müssen neu gestellt werden.</summary>
[BroadcastReceiver(Exported = false)]
[IntentFilter([Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced, Intent.ActionTimeChanged, Intent.ActionTimezoneChanged])]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent?.Action is Intent.ActionBootCompleted or Intent.ActionMyPackageReplaced) Host.ForgetShown();
        SyncJob.Schedule(context!);
        this.Work(() => Host.RunSync(8));
    }
}

/// <summary>Holt auch bei geschlossener App etwa alle 15 Minuten Neues vom PC.</summary>
[Service(Exported = false, Permission = "android.permission.BIND_JOB_SERVICE")]
public sealed class SyncJob : JobService
{
    const int Id = 1;

    public static void Schedule(Context c)
    {
        var s = (JobScheduler)c.GetSystemService(Context.JobSchedulerService)!;
        if (s.GetPendingJob(Id) is not null) return;
        s.Schedule(new JobInfo.Builder(Id, new ComponentName(c, Java.Lang.Class.FromType(typeof(SyncJob))))
            .SetPeriodic(15 * 60 * 1000)!.SetRequiredNetworkType(NetworkType.Any)!.SetPersisted(true)!.Build()!);
    }

    public override bool OnStartJob(JobParameters? p)
    {
        _ = Task.Run(async () =>
        {
            try { await Host.RunSync(); }
            catch (Exception e) { Android.Util.Log.Error("Otter", e.ToString()); }
            finally { JobFinished(p, false); }
        });
        return true;
    }

    public override bool OnStopJob(JobParameters? p) => false;
}
