using System.Text.RegularExpressions;

namespace OtterBuddy.Core;

public enum QuickKind { Todo, Reminder, Appointment }

/// <param name="HasTime">false: nur ein Tag genannt, Due steht dann auf 9 Uhr.</param>
/// <param name="Length">Dauer, falls „16 bis 18 Uhr“ angegeben ist.</param>
public sealed record QuickEntry(QuickKind Kind, string Text, DateTime? Due = null, Repeat Repeat = Repeat.None, bool HasTime = false, TimeSpan? Length = null)
{
    public Appointment ToAppointment(int? leadMinutes)
    {
        var due = Due ?? throw new InvalidOperationException("Ohne Tag kein Termin");
        return new Appointment
        {
            Title = Text, AllDay = !HasTime, LeadMinutes = leadMinutes,
            Start = HasTime ? due : due.Date, End = HasTime ? due + (Length ?? TimeSpan.FromHours(1)) : due.Date,
            Series = Repeat == Repeat.Weekly ? Series.Weekly : Series.None,
        };
    }
}

/// <summary>
/// Versteht Eingaben wie „morgen 9 Uhr Zahnarzt“ oder „in 20 min Tee“. Ist ein Tag genannt, wird es ein Termin,
/// nur eine Uhrzeit oder Dauer wird eine Erinnerung, sonst ein Todo. „Termin:“ und „Erinnerung:“ davor legen es fest.
/// </summary>
public static partial class QuickParser
{
    static readonly string[] Days = ["sonntag", "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag"];
    const string DayNames = "montag|dienstag|mittwoch|donnerstag|freitag|samstag|sonntag";
    const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\bin\s+(\d{1,3})\s*(minuten?|min|m|stunden?|std|h)\b\.?", O)] private static partial Regex InRx();
    [GeneratedRegex(@"\b(täglich|jeden\s+tag|werktags|wöchentlich)\b", O)] private static partial Regex RepeatRx();
    [GeneratedRegex(@"\bjede[nr]?\s+(" + DayNames + @")\b", O)] private static partial Regex EveryDayRx();
    [GeneratedRegex(@"\bam\s+(\d{1,2})\.\s?(\d{1,2})\b\.?(\d{4})?|(?<![\d.])(\d{1,2})\.(\d{1,2})\.(\d{4})?(?!\d)|(?<![\d.])(?<!um\s+)(\d{1,2})\.(\d{1,2})(?=\s+(?:um|ab|von|\d{1,2}:\d\d|\d{1,2}\s*uhr))", O)] private static partial Regex DateRx();
    [GeneratedRegex(@"\b(heute|übermorgen|morgen)\b", O)] private static partial Regex RelDayRx();
    [GeneratedRegex(@"\b(am\s+(?:nächsten\s+|kommenden\s+)?|nächsten\s+|kommenden\s+|diesen\s+)?(" + DayNames + @")\b", O)] private static partial Regex WeekdayRx();
    [GeneratedRegex(@"\b(?:um\s+|ab\s+)?([01]?\d|2[0-3]):([0-5]\d)(?:\s*uhr)?\b|\b(?:um\s+|ab\s+)?([01]?\d|2[0-3])\.([0-5]\d)\s*uhr\b|\b(?:um\s+|ab\s+)?([01]?\d|2[0-3])\s*uhr\b|\b(?:um|ab)\s+([01]?\d|2[0-3])\b(?!\s*[.,]?\d)", O)]
    private static partial Regex TimeRx();
    [GeneratedRegex(@"\b(?:von\s+)?([01]?\d|2[0-3])(?::([0-5]\d))?\s*(?:uhr\s*)?(?:bis|-|–)\s*([01]?\d|2[0-3])(?::([0-5]\d))?\s*uhr\b|\b(?:von\s+)?([01]?\d|2[0-3]):([0-5]\d)\s*(?:bis|-|–)\s*([01]?\d|2[0-3]):([0-5]\d)\b", O)]
    private static partial Regex RangeRx();
    [GeneratedRegex(@"^\s*(termin|erinnerung)\s*:\s*", O)] private static partial Regex PrefixRx();
    [GeneratedRegex(@"\s{2,}")] private static partial Regex Spaces();

    public static QuickEntry Parse(string input, DateTime now)
    {
        var prefix = PrefixRx().Match(input);
        var e = Read(prefix.Success ? input[prefix.Length..] : input, now);
        if (!prefix.Success) return e;
        return e with { Kind = prefix.Groups[1].Value.Equals("termin", StringComparison.OrdinalIgnoreCase) ? QuickKind.Appointment : QuickKind.Reminder };
    }

    static QuickEntry Read(string input, DateTime now)
    {
        var s = input.Trim();
        var original = s;

        if (InRx().Match(s) is { Success: true } inM)
        {
            var n = int.Parse(inM.Groups[1].Value);
            var hours = inM.Groups[2].Value[0] is 's' or 'S' or 'h' or 'H';
            return new(QuickKind.Reminder, Clean(Cut(s, inM), original), hours ? now.AddHours(n) : now.AddMinutes(n), HasTime: true);
        }

        var repeat = Repeat.None;
        DateTime? day = null;
        int? weekday = null;
        var strongDay = false;   // reicht auch ohne Uhrzeit für eine Erinnerung

        if (EveryDayRx().Match(s) is { Success: true } ev)
        {
            repeat = Repeat.Weekly; strongDay = true;
            weekday = Array.IndexOf(Days, ev.Groups[1].Value.ToLowerInvariant());
            s = Cut(s, ev);
        }
        else if (RepeatRx().Match(s) is { Success: true } rp)
        {
            var v = rp.Value.ToLowerInvariant();
            repeat = v == "werktags" ? Repeat.Weekdays : v == "wöchentlich" ? Repeat.Weekly : Repeat.Daily;
            strongDay = true;
            s = Cut(s, rp);
        }

        // Das Datum zuerst, sonst hielte man „31.12 um 16 Uhr“ für eine krumme Uhrzeit.
        if (weekday is null && DateRx().Match(s) is { Success: true } dm && TryDate(dm, now, out var date))
        {
            day = date; strongDay = true; s = Cut(s, dm);
        }

        TimeSpan? at = null, length = null;
        static TimeSpan T(Group h, Group m) => new(int.Parse(h.Value), m.Success ? int.Parse(m.Value) : 0, 0);
        if (RangeRx().Match(s) is { Success: true } range)
        {
            var g = range.Groups;
            var o = g[1].Success ? 1 : 5;
            at = T(g[o], g[o + 1]);
            length = T(g[o + 2], g[o + 3]) - at;
            if (length <= TimeSpan.Zero) length += TimeSpan.FromDays(1);    // 22 bis 2 Uhr
            s = Cut(s, range);
        }
        else if (TimeRx().Match(s) is { Success: true } time)
        {
            var g = time.Groups;
            at = g[1].Success ? T(g[1], g[2]) : g[3].Success ? T(g[3], g[4]) : TimeSpan.FromHours(int.Parse(g[5].Success ? g[5].Value : g[6].Value));
            s = Cut(s, time);
        }

        var skipToday = false;
        if (weekday is null && day is null)
        {
            if (RelDayRx().Match(s) is { Success: true } rel)
            {
                var v = rel.Value.ToLowerInvariant();
                if (v != "heute" || at is not null)
                {
                    day = now.Date.AddDays(v == "heute" ? 0 : v == "morgen" ? 1 : 2);
                    strongDay = true; s = Cut(s, rel);
                }
            }
            else if (WeekdayRx().Match(s) is { Success: true } wd && (wd.Groups[1].Success || at is not null))
            {
                weekday = Array.IndexOf(Days, wd.Groups[2].Value.ToLowerInvariant());
                skipToday = wd.Groups[1].Value.Contains("nächsten", StringComparison.OrdinalIgnoreCase);
                strongDay = true; s = Cut(s, wd);
            }
        }

        if (at is null && !strongDay) return new(QuickKind.Todo, original);

        var t = at ?? TimeSpan.FromHours(9);
        DateTime due;
        if (weekday is { } w)
        {
            due = now.Date.AddDays((w - (int)now.DayOfWeek + 7) % 7) + t;
            if (due <= now && (at is not null || repeat != Repeat.None) || skipToday && due.Date == now.Date) due = due.AddDays(7);
        }
        else if (day is { } d) due = d + t;
        else
        {
            due = now.Date + t;
            if (due <= now) due = due.AddDays(1);
            if (repeat == Repeat.Weekdays)
                while (due.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) due = due.AddDays(1);
        }
        // Täglich und werktags kennt nur die Erinnerung.
        var dated = strongDay && repeat is Repeat.None or Repeat.Weekly && (weekday ?? (object?)day) is not null;
        return new(dated ? QuickKind.Appointment : QuickKind.Reminder, Clean(s, original), due, repeat, at is not null, length);
    }

    static bool TryDate(Match m, DateTime now, out DateTime date)
    {
        date = default;
        var g = m.Groups[1].Success ? 1 : m.Groups[4].Success ? 4 : 7;
        int d = int.Parse(m.Groups[g].Value), mo = int.Parse(m.Groups[g + 1].Value);
        var year = g < 7 && m.Groups[g + 2].Success ? int.Parse(m.Groups[g + 2].Value) : (int?)null;
        var y = year ?? now.Year;
        if (y < 1 || mo is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return false;
        date = new DateTime(y, mo, d);
        if (year is null && date < now.Date) date = date.AddYears(1);
        return true;
    }

    static string Cut(string s, Match m) => s.Remove(m.Index, m.Length);
    static string Clean(string s, string fallback)
    {
        s = Spaces().Replace(s, " ").Trim(' ', ',', '-', ':');
        return s.Length == 0 ? fallback : s;
    }
}
