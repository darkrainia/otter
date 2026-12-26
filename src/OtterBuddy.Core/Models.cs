namespace OtterBuddy.Core;

public enum Repeat { None, Daily, Weekdays, Weekly }

public sealed class Reminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public DateTime Due { get; set; }
    public Repeat Repeat { get; set; }
    public DateTime? SnoozedUntil { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime NextAt => SnoozedUntil ?? Due;
}

public sealed class Todo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public DateTime Created { get; set; }
    public DateTime? DoneAt { get; set; }
}

public sealed class LogEntry
{
    public DateTime At { get; set; }
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
}

public sealed class Settings
{
    public bool Sound { get; set; } = true;
    public bool Autostart { get; set; } = true;
    public double? X { get; set; }
    public double? Y { get; set; }
    public int OtterWidth { get; set; } = 150;
    public int WorkMinutes { get; set; } = 25;
    public int ShortBreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 15;
    public int BlocksUntilLongBreak { get; set; } = 4;
    /// <summary>Vorgabe für neue Termine, null = keine Erinnerung.</summary>
    public int? DefaultLeadMinutes { get; set; } = 60;
    public bool Welcomed { get; set; }
}

public sealed class AppData
{
    public Settings Settings { get; set; } = new();
    public List<Reminder> Reminders { get; set; } = [];
    public List<Todo> Todos { get; set; } = [];
    public List<Appointment> Appointments { get; set; } = [];
    public List<LogEntry> Log { get; set; } = [];
    /// <summary>Erledigte Pomodoro-Blöcke je Tag (Schlüssel yyyy-MM-dd).</summary>
    public Dictionary<string, int> Blocks { get; set; } = [];
    /// <summary>Blöcke anderer Geräte (Schlüssel yyyy-MM-dd:Gerät).</summary>
    public Dictionary<string, int> OtherBlocks { get; set; } = [];
}
