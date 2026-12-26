using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OtterBuddy;

/// <summary>Zeichen aus der Windows-Symbolschrift.</summary>
static class Glyphs
{
    public const string Phone = "\uE8EA", Calendar = "\uE787", Left = "\uE76B", Right = "\uE76C", Day = "\uE80F", Bell = "\uEA8F", Check = "\uE73A", Timer = "\uE916", Chart = "\uE9D2", History = "\uE81C",
        Gear = "\uE713", Close = "\uE711", Sound = "\uE767", Mute = "\uE74F", Moon = "\uE708", Add = "\uE710", Delete = "\uE74D",
        Edit = "\uE70F", Play = "\uE768", Pause = "\uE769", Stop = "\uE71A", Skip = "\uE893", Power = "\uE7E8", Coffee = "\uEC32",
        Minus = "\uE738", Repeat = "\uE8EE", Folder = "\uE8B7", Refresh = "\uE72C";
}

/// <summary>Kleine Bausteine, damit die Module kurz bleiben.</summary>
static class Ui
{
    public static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public static T Res<T>(string key) => (T)Application.Current.FindResource(key);
    public static Brush B(string key) => Res<Brush>(key);
    public static string Count(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";
    public static string Clock(TimeSpan t)
    {
        var s = (int)Math.Ceiling(t.TotalSeconds);
        return $"{s / 60:00}:{s % 60:00}";
    }

    public static string Date(DateTime d) => d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    public static bool TryDate(string s, out DateTime d) =>
        DateTime.TryParseExact(s.Trim(), ["d.M.yyyy", "d.M.yy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && d.Year is >= 1900 and < 2200;
    public static bool TryTime(string s, out TimeSpan t)
    {
        var ok = DateTime.TryParseExact(s.Trim(), ["H:mm", "H.mm", "%H"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d);
        t = d.TimeOfDay;
        return ok;
    }

    public static string When(DateTime d) => $"{Day(d)}, {d:HH:mm}";

    public static string Day(DateTime d)
    {
        var days = (d.Date - DateTime.Now.Date).Days;
        return days switch
        {
            0 => "heute",
            1 => "morgen",
            -1 => "gestern",
            > 1 and < 7 => d.ToString("dddd", De),
            _ => d.ToString(d.Year == DateTime.Now.Year ? "ddd, d. MMM" : "d. MMM yyyy", De),
        };
    }

    public static TextBlock Text(string s, double size = 13, string brush = "Text", bool bold = false) => new()
    {
        Text = s, FontSize = size, Foreground = B(brush), TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Glyph(string g, double size = 13, string brush = "Text2") => new()
    {
        Text = g, FontFamily = Res<FontFamily>("Icons"), FontSize = size, Foreground = B(brush),
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
    };

    public static Button Btn(string text, Action run, bool primary = false, string? glyph = null)
    {
        object content = text;
        if (glyph is not null)
        {
            var g = Glyph(glyph, 12, "Text");
            g.Margin = new Thickness(0, 0, 7, 0);
            content = Row(g, Text(text, 12.5));
        }
        var b = new Button { Content = content, Style = Res<Style>(primary ? "BtnPrimary" : "Btn") };
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        b.Click += (_, _) => run();
        return b;
    }

    public static Button IconBtn(string glyph, string tip, Action run)
    {
        var b = new Button { Content = glyph, ToolTip = tip, Style = Res<Style>("BtnIcon") };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => run();
        return b;
    }

    public static TextBox Field(string placeholder, Action? enter = null)
    {
        var t = new TextBox { Tag = placeholder, Style = Res<Style>("Field") };
        System.Windows.Automation.AutomationProperties.SetName(t, placeholder);
        if (enter is not null) t.KeyDown += (_, e) => { if (e.Key == Key.Enter) { enter(); e.Handled = true; } };
        return t;
    }

    public static StackPanel Row(params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static StackPanel Col(params UIElement[] items)
    {
        var p = new StackPanel();
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    /// <summary>Mitte dehnt sich, links und rechts so breit wie nötig.</summary>
    public static Grid Bar(UIElement? left, UIElement middle, UIElement? right, double gap = 10)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void Put(UIElement? e, int c, Thickness m)
        {
            if (e is null) return;
            Grid.SetColumn(e, c);
            if (e is FrameworkElement f && f.Margin == default) f.Margin = m;
            g.Children.Add(e);
        }
        Put(left, 0, new Thickness(0, 0, gap, 0));
        Put(middle, 1, default);
        Put(right, 2, new Thickness(gap, 0, 0, 0));
        return g;
    }

    public static Border Card(UIElement child, double bottom = 6) => new()
    {
        Child = child, Background = B("Fill"), BorderBrush = B("Line"), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 8, 8, 8), Margin = new Thickness(0, 0, 0, bottom),
        MinHeight = 46,
    };

    public static TextBlock Section(string s)
    {
        var t = Text(s, 12, "Text2", true);
        t.Margin = new Thickness(2, 14, 0, 7);
        return t;
    }

    public static TextBlock Empty(string s)
    {
        var t = Text(s, 13, "Text3");
        t.Margin = new Thickness(2, 6, 0, 6);
        return t;
    }

    public static CheckBox Toggle(string name, bool on, Action<bool> set)
    {
        var c = new CheckBox { IsChecked = on, Style = Res<Style>("Toggle"), VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(c, name);
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }

    public static CheckBox Tick(string name, bool on, Action<bool> set)
    {
        var c = new CheckBox { IsChecked = on, Style = Res<Style>("Tick") };
        System.Windows.Automation.AutomationProperties.SetName(c, name);
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }

    /// <summary>Auswahl nebeneinander, wie die Reiter im Admin-Menü.</summary>
    public static Border Segments<T>(IEnumerable<(T Value, string Label)> items, T selected, Action<T> pick)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var group = Guid.NewGuid().ToString();
        foreach (var (value, label) in items)
        {
            var r = new RadioButton { Content = label, GroupName = group, Style = Res<Style>("Seg"), IsChecked = Equals(value, selected) };
            r.Click += (_, _) => pick(value);
            row.Children.Add(r);
        }
        return new Border
        {
            Child = row, Background = B("Fill"), BorderBrush = B("Line"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    public static StackPanel Stepper(string name, int value, int min, int max, int step, Action<int> set)
    {
        var label = Text(value.ToString(), 13, "Text", true);
        label.Width = 34;
        label.TextAlignment = TextAlignment.Center;
        void Move(int d)
        {
            value = Math.Clamp(value + d, min, max);
            label.Text = value.ToString();
            set(value);
        }
        return Row(IconBtn(Glyphs.Minus, $"{name} verringern", () => Move(-step)), label, IconBtn(Glyphs.Add, $"{name} erhöhen", () => Move(step)));
    }
}
