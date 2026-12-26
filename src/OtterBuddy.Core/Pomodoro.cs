namespace OtterBuddy.Core;

public enum Phase { Idle, Work, ShortBreak, LongBreak }

/// <summary>Pomodoro-Ablauf. Pausen starten von selbst, der nächste Arbeitsblock erst auf Klick.</summary>
/// <param name="standbyCounts">Am Handy schläft die App ständig, dort läuft die Zeit trotzdem weiter.</param>
public sealed class Pomodoro(Store store, Func<DateTime>? clock = null, bool standbyCounts = false)
{
    readonly Func<DateTime> _now = clock ?? (() => DateTime.Now);
    DateTime _endsAt, _lastTick;
    TimeSpan _left;

    public Phase Phase { get; private set; }
    public bool Paused { get; private set; }
    /// <summary>Durch „Nicht stören“ angehalten, läuft danach von selbst weiter.</summary>
    public bool Suspended { get; private set; }
    /// <summary>Fertige Blöcke seit der letzten langen Pause.</summary>
    public int Round { get; private set; }

    public bool Running => Phase != Phase.Idle && !Paused && !Suspended;
    public TimeSpan Total { get; private set; }
    public TimeSpan Left
    {
        get
        {
            if (Phase == Phase.Idle) return TimeSpan.Zero;
            var l = Running ? _endsAt - _now() : _left;
            return l < TimeSpan.Zero ? TimeSpan.Zero : l;
        }
    }

    /// <summary>Meldet die beendete Phase.</summary>
    public event Action<Phase>? Finished;
    public event Action? Changed;

    public DateTime? EndsAt => Running ? _endsAt : null;

    /// <summary>Zustand zum Speichern, wenn die App beendet werden kann.</summary>
    public string Snapshot() => string.Join('|', (int)Phase, Paused, Round, Total.Ticks, _left.Ticks, _endsAt.Ticks);

    public void Restore(string? s)
    {
        if (s?.Split('|') is not [var phase, var paused, var round, var total, var left, var ends]) return;
        (Phase, Paused, Round) = ((Phase)int.Parse(phase), bool.Parse(paused), int.Parse(round));
        (Total, _left, _endsAt) = (new TimeSpan(long.Parse(total)), new TimeSpan(long.Parse(left)), new DateTime(long.Parse(ends)));
        _lastTick = _now();
    }

    public void StartWork() => Begin(Phase.Work);

    void Begin(Phase p)
    {
        var s = store.Settings;
        Phase = p;
        Paused = false;
        Total = TimeSpan.FromMinutes(Math.Max(1, p switch
        {
            Phase.Work => s.WorkMinutes,
            Phase.LongBreak => s.LongBreakMinutes,
            _ => s.ShortBreakMinutes,
        }));
        _left = Total;
        _lastTick = _now();
        _endsAt = _lastTick + Total;
        Changed?.Invoke();
    }

    public void TogglePause()
    {
        if (Phase == Phase.Idle) return;
        Halt(() => Paused = !Paused);
    }

    public void Suspend(bool on)
    {
        if (Suspended == on) return;
        Halt(() => Suspended = on);
    }

    void Halt(Action flip)
    {
        var left = Left;
        flip();
        _left = left;
        _lastTick = _now();
        _endsAt = _lastTick + left;
        Changed?.Invoke();
    }

    public void Stop()
    {
        Phase = Phase.Idle;
        Paused = false;
        Round = 0;
        Changed?.Invoke();
    }

    /// <summary>Überspringt die Phase. Ein übersprungener Arbeitsblock zählt nicht.</summary>
    public void Skip()
    {
        if (Phase == Phase.Work) Begin(Phase.ShortBreak);
        else if (Phase != Phase.Idle) Begin(Phase.Work);
    }

    public void Tick()
    {
        var now = _now();
        var gap = now - _lastTick;
        _lastTick = now;
        if (!Running) return;
        // War der PC im Standby, zählt diese Zeit nicht als Arbeit oder Pause.
        if (!standbyCounts && gap > TimeSpan.FromMinutes(1)) _endsAt += gap;
        if (now < _endsAt) return;

        var done = Phase;
        if (done == Phase.Work)
        {
            Round++;
            store.AddBlock();
            var isLong = Round >= Math.Max(1, store.Settings.BlocksUntilLongBreak);
            if (isLong) Round = 0;
            Begin(isLong ? Phase.LongBreak : Phase.ShortBreak);
        }
        else
        {
            Phase = Phase.Idle;
            Changed?.Invoke();
        }
        Finished?.Invoke(done);
    }
}
