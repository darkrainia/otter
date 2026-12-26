using System.Text.Json.Serialization;

namespace OtterBuddy.Core;

public enum Series { None, Weekly, Monthly, Yearly }

public sealed class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public DateTime Start { get; set; }
    /// <summary>Ende. Bei ganztägigen Terminen der letzte Tag (einschließlich).</summary>
    public DateTime End { get; set; }
    public bool AllDay { get; set; }
    public string Place { get; set; } = "";
    public string Note { get; set; } = "";
    public Series Series { get; set; }
    /// <summary>Einzeln gelöschte Tage einer Serie.</summary>
    public List<DateTime> Skipped { get; set; } = [];
    /// <summary>Minuten vor Beginn, null = keine Erinnerung. Ganztägige Termine zählen ab 9 Uhr.</summary>
    public int? LeadMinutes { get; set; }
    /// <summary>Beginn des letzten Termins, der schon bestätigt wurde.</summary>
    public DateTime? Handled { get; set; }
    public DateTime? SnoozedUntil { get; set; }

    [JsonIgnore] public TimeSpan Length => End - Start;
}

/// <summary>Ein konkretes Vorkommen eines (vielleicht wiederkehrenden) Termins.</summary>
public sealed record Occurrence(Appointment Item, DateTime Start)
{
    public DateTime End => Start + Item.Length;
    public DateTime LastDay => Item.AllDay || End <= Start ? End.Date : End.AddTicks(-1).Date;   // bis 0:00 Uhr zählt zum Vortag
    /// <summary>Ab wann der Termin vorbei ist. Ohne Ende gilt eine Stunde.</summary>
    public DateTime Over => Item.AllDay ? End.Date.AddDays(1) : End > Start ? End : Start.AddHours(1);
    public DateTime Anchor => Item.AllDay ? Start.Date.AddHours(9) : Start;
    public DateTime? RemindAt => Item.LeadMinutes is { } m ? Anchor.AddMinutes(-m) : null;
}

public static class CalendarMath
{
    static DateTime Nth(Appointment a, int n) => a.Series switch
    {
        Series.Weekly => a.Start.AddDays(7 * n),
        Series.Monthly => a.Start.AddMonths(n),   // der 31. rutscht in kurzen Monaten auf den letzten Tag
        Series.Yearly => a.Start.AddYears(n),
        _ => a.Start,
    };

    /// <summary>Alle Vorkommen, die einen Tag zwischen from und to (einschließlich) berühren.</summary>
    public static IEnumerable<Occurrence> Between(Appointment a, DateTime from, DateTime to)
    {
        from = from.Date; to = to.Date;
        var n = 0;
        if (a.Series != Series.None)
        {
            var days = (from - a.Start.Date - a.Length).TotalDays;
            n = Math.Max(0, (int)(days / a.Series switch { Series.Weekly => 7, Series.Monthly => 31, _ => 366 }) - 1);
        }
        for (; ; n++)
        {
            var o = new Occurrence(a, Nth(a, n));
            if (o.Start.Date > to) yield break;
            if (o.LastDay >= from && !a.Skipped.Contains(o.Start.Date)) yield return o;
            if (a.Series == Series.None) yield break;
        }
    }

    public static List<Occurrence> Between(IEnumerable<Appointment> all, DateTime from, DateTime to) =>
        all.SelectMany(a => Between(a, from, to)).OrderBy(o => o.Item.AllDay ? o.Start.Date : o.Start).ThenBy(o => o.Item.Title).ToList();

    /// <summary>Das Vorkommen, an das jetzt erinnert werden soll. Schon vergangene Termine klingeln nicht nach.</summary>
    public static Occurrence? Due(Appointment a, DateTime now)
    {
        if (a.LeadMinutes is not { } lead) return null;
        foreach (var o in Between(a, now, now.AddMinutes(lead).AddDays(1)))
        {
            if (o.Over <= now || o.Start <= a.Handled) continue;
            return (a.SnoozedUntil ?? o.RemindAt) <= now ? o : null;
        }
        return null;
    }
}
