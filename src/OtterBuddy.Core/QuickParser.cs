using System.Text.RegularExpressions;

namespace OtterBuddy.Core;

public sealed record QuickEntry(string Text, DateTime? Due, Repeat Repeat);

/// <summary>Versteht Eingaben wie „morgen 9 Uhr Zahnarzt“ oder „in 20 min Tee“. Ohne Zeitangabe wird es ein Todo.</summary>
public static partial class QuickParser
{
    static readonly string[] Days = ["sonntag", "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag"];
    const string DayNames = "montag|dienstag|mittwoch|donnerstag|freitag|samstag|sonntag";
    const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\bin\s+(\d{1,3})\s*(minuten?|min|m|stunden?|std|h)\b\.?", O)] private static partial Regex InRx();
    [GeneratedRegex(@"\b(täglich|jeden\s+tag|werktags|wöchentlich)\b", O)] private static partial Regex RepeatRx();
    [GeneratedRegex(@"\bjede[nr]?\s+(" + DayNames + @")\b", O)] private static partial Regex EveryDayRx();
    [GeneratedRegex(@"\b(?:am\s+)?(\d{1,2})\.(\d{1,2})\.(\d{4})?(?!\d)", O)] private static partial Regex DateRx();
    [GeneratedRegex(@"\b(heute|übermorgen|morgen)\b", O)] private static partial Regex RelDayRx();
    [GeneratedRegex(@"\b(am\s+|nächsten\s+)?(" + DayNames + @")\b", O)] private static partial Regex WeekdayRx();
    [GeneratedRegex(@"\b(?:um\s+)?([01]?\d|2[0-3]):([0-5]\d)(?:\s*uhr)?\b|\b(?:um\s+)?([01]?\d|2[0-3])\s*uhr\b|\bum\s+([01]?\d|2[0-3])\b(?!\s*[.,]?\d)", O)]
    private static partial Regex TimeRx();
    [GeneratedRegex(@"\s{2,}")] private static partial Regex Spaces();

    public static QuickEntry Parse(string input, DateTime now)
    {
        var s = input.Trim();
        var original = s;

        if (InRx().Match(s) is { Success: true } inM)
        {
            var n = int.Parse(inM.Groups[1].Value);
            var hours = inM.Groups[2].Value[0] is 's' or 'S' or 'h' or 'H';
            return new(Clean(Cut(s, inM), original), hours ? now.AddHours(n) : now.AddMinutes(n), Repeat.None);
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

        var time = TimeRx().Match(s);
        TimeSpan? at = null;
        if (time.Success)
        {
            var g = time.Groups;
            at = g[1].Success ? new TimeSpan(int.Parse(g[1].Value), int.Parse(g[2].Value), 0)
               : TimeSpan.FromHours(int.Parse(g[3].Success ? g[3].Value : g[4].Value));
            s = Cut(s, time);
        }

        if (weekday is null)
        {
            if (DateRx().Match(s) is { Success: true } dm && TryDate(dm, now, out var date))
            {
                day = date; strongDay = true; s = Cut(s, dm);
            }
            else if (RelDayRx().Match(s) is { Success: true } rel)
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
                strongDay = true; s = Cut(s, wd);
            }
        }

        if (at is null && !strongDay) return new(original, null, Repeat.None);

        var t = at ?? TimeSpan.FromHours(9);
        DateTime due;
        if (weekday is { } w)
        {
            due = now.Date.AddDays((w - (int)now.DayOfWeek + 7) % 7) + t;
            if (due <= now) due = due.AddDays(7);
        }
        else if (day is { } d) due = d + t;
        else
        {
            due = now.Date + t;
            if (due <= now) due = due.AddDays(1);
            if (repeat == Repeat.Weekdays)
                while (due.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) due = due.AddDays(1);
        }
        return new(Clean(s, original), due, repeat);
    }

    static bool TryDate(Match m, DateTime now, out DateTime date)
    {
        date = default;
        int d = int.Parse(m.Groups[1].Value), mo = int.Parse(m.Groups[2].Value);
        var y = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : now.Year;
        if (y < 1 || mo is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return false;
        date = new DateTime(y, mo, d);
        if (!m.Groups[3].Success && date < now.Date) date = date.AddYears(1);
        return true;
    }

    static string Cut(string s, Match m) => s.Remove(m.Index, m.Length);
    static string Clean(string s, string fallback)
    {
        s = Spaces().Replace(s, " ").Trim(' ', ',', '-', ':');
        return s.Length == 0 ? fallback : s;
    }
}
