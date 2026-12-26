using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

sealed class CalendarModule(App app) : Module(app)
{
    ContentControl _host = null!;
    TextBlock _month = null!, _dayTitle = null!;
    Grid _grid = null!;
    StackPanel _list = null!;
    AppointmentForm? _form;
    DateTime _first = FirstOf(DateTime.Now), _day = DateTime.Now.Date;
    /// <summary>Serientermin, bei dem gerade „nur diesen oder alle löschen“ gefragt wird.</summary>
    static Occurrence? _asking;

    public override string Id => "kalender";
    public override string Title => "Kalender";
    public override string Sub => "Doppelklick auf einen Tag legt einen Termin an.";
    public override string Glyph => Glyphs.Calendar;
    public override string? Badge => Store.AppointmentsOn(DateTime.Now).Count(o => o.Over > DateTime.Now) is > 0 and var n ? n.ToString() : null;

    static DateTime FirstOf(DateTime d) => new(d.Year, d.Month, 1);

    public override FrameworkElement Open()
    {
        _asking = null;
        _first = FirstOf(DateTime.Now);
        _day = DateTime.Now.Date;
        _host = new ContentControl { Focusable = false };
        ShowCalendar();
        return _host;
    }

    void ShowCalendar()
    {
        _form = null;
        _month = Ui.Text("", 15, "Text", true);
        var today = Ui.Btn("Heute", () => Go(DateTime.Now.Date));
        today.Margin = new Thickness(0, 0, 6, 0);
        var nav = Ui.Row(today, Ui.IconBtn(Glyphs.Left, "Voriger Monat", () => Turn(-1)), Ui.IconBtn(Glyphs.Right, "Nächster Monat", () => Turn(1)));
        _grid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        for (var c = 0; c < 7; c++) _grid.ColumnDefinitions.Add(new ColumnDefinition());
        _dayTitle = Ui.Section("");
        var head = Ui.Bar(null, _dayTitle, Ui.Btn("Neuer Termin", () => New(_day), true, Glyphs.Add));
        head.Margin = new Thickness(0, 10, 0, 8);
        _dayTitle.Margin = new Thickness(2, 0, 0, 0);
        _list = new StackPanel();
        _host.Content = Ui.Col(Ui.Bar(null, _month, nav), _grid, head, _list);
        Refresh();
    }

    void Turn(int months)
    {
        _first = _first.AddMonths(months);
        _day = _first == FirstOf(DateTime.Now) ? DateTime.Now.Date : _first;
        _asking = null;
        Refresh();
    }

    void Go(DateTime day)
    {
        _day = day;
        _first = FirstOf(day);
        _asking = null;
        Refresh();
    }

    internal void New(DateTime day)
    {
        var now = DateTime.Now;
        var start = day == now.Date && now.Hour < 23 ? day.AddHours(now.Hour + 1) : day.AddHours(9);
        Edit(new Appointment { Start = start, End = start.AddHours(1), LeadMinutes = Store.Settings.DefaultLeadMinutes });
    }

    internal void EditFirst() => Edit(Store.Data.Appointments[0]);

    void Edit(Appointment a)
    {
        _form = new AppointmentForm(Store, a, saved =>
        {
            if (saved) (_day, _first) = (a.Start.Date, FirstOf(a.Start));
            ShowCalendar();
        });
        _host.Content = _form.View;
        _form.Focus();
    }

    public override void Refresh()
    {
        if (_form is not null) return;      // Eingaben nicht verlieren
        _month.Text = _first.ToString("MMMM yyyy", Ui.De);
        var from = _first.AddDays(-(((int)_first.DayOfWeek + 6) % 7));
        var weeks = (int)Math.Ceiling((_first.AddMonths(1) - from).TotalDays / 7);
        var all = CalendarMath.Between(Store.Data.Appointments, from, from.AddDays(weeks * 7 - 1));

        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        for (var r = 0; r <= weeks; r++) _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var c = 0; c < 7; c++)
        {
            var t = Ui.Text(from.AddDays(c).ToString("ddd", Ui.De), 11, "Text3", true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 0, 0, 4);
            Put(t, 0, c);
        }
        for (var i = 0; i < weeks * 7; i++)
        {
            var d = from.AddDays(i);
            Put(Cell(d, all.Count(o => o.Start.Date <= d && o.LastDay >= d), Store.Data.Reminders.Any(r => r.NextAt.Date == d)), i / 7 + 1, i % 7);
        }

        _dayTitle.Text = _day == DateTime.Now.Date ? $"Heute, {_day.ToString("d. MMMM", Ui.De)}" : _day.ToString("dddd, d. MMMM", Ui.De);
        _list.Children.Clear();
        var items = Store.AppointmentsOn(_day);
        var reminders = Store.Data.Reminders.Where(r => r.NextAt.Date == _day).OrderBy(r => r.NextAt).ToList();
        if (items.Count == 0 && reminders.Count == 0) _list.Children.Add(Ui.Empty("Nichts eingetragen."));
        foreach (var o in items) _list.Children.Add(Card(App, o, _day, () => Edit(o.Item)));
        foreach (var r in reminders) _list.Children.Add(RemindersModule.Card(App, r, null));
    }

    void Put(UIElement e, int row, int col)
    {
        Grid.SetRow(e, row);
        Grid.SetColumn(e, col);
        _grid.Children.Add(e);
    }

    Button Cell(DateTime d, int count, bool reminder)
    {
        var today = d == DateTime.Now.Date;
        var number = Ui.Text(d.Day.ToString(), 13, today ? "AccentText" : d.Month == _first.Month ? "Text" : "Text3", today);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = 5, Margin = new Thickness(0, 2, 0, 0) };
        void Dot(string brush) => dots.Children.Add(new Ellipse { Width = 5, Height = 5, Margin = new Thickness(1.5, 0, 1.5, 0), Fill = Ui.B(brush) });
        for (var i = 0; i < Math.Min(count, 3); i++) Dot("Accent");
        if (reminder) Dot("Warn");
        var b = new Button
        {
            Style = Ui.Res<Style>("Btn"), Content = Ui.Col(number, dots), Padding = new Thickness(0, 4, 0, 5), Margin = new Thickness(1.5),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.B(d == _day ? "AccentSoft" : "Fill"), BorderBrush = Ui.B(d == _day ? "AccentRim" : "Line"),
            ToolTip = (count, reminder) switch
            {
                (0, false) => null,
                (0, true) => "Erinnerung",
                (_, false) => Ui.Count(count, "Termin", "Termine"),
                _ => Ui.Count(count, "Termin", "Termine") + " und Erinnerung",
            },
        };
        System.Windows.Automation.AutomationProperties.SetName(b, d.ToString("d. MMMM yyyy", Ui.De));
        // Der erste Klick baut das Raster neu auf, deshalb zählt der Doppelklick über ClickCount.
        b.PreviewMouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { e.Handled = true; New(d); } };
        b.Click += (_, _) => Go(d);
        return b;
    }

    /// <summary>„14:00–15:30“, „ganztägig“ oder mit Datum, wenn der Termin über mehrere Tage geht.</summary>
    public static string Span(Occurrence o)
    {
        var several = o.LastDay > o.Start.Date;
        string D(DateTime d) => d.ToString("ddd, d. MMM", Ui.De);
        if (o.Item.AllDay) return several ? $"{D(o.Start)} bis {D(o.End)}" : "ganztägig";
        if (o.End <= o.Start) return $"{o.Start:HH:mm}";
        return several ? $"{D(o.Start)} {o.Start:HH:mm} bis {D(o.End)} {o.End:HH:mm}" : $"{o.Start:HH:mm}–{o.End:HH:mm}";
    }

    public static Border Card(App app, Occurrence o, DateTime day, Action? edit)
    {
        var a = o.Item;
        var past = o.Over <= DateTime.Now;
        var details = Span(o) + a.Series switch { Series.Weekly => ", wöchentlich", Series.Monthly => ", monatlich", Series.Yearly => ", jährlich", _ => "" };
        var info = Ui.Col(Ui.Text(a.Title, 13, past ? "Text2" : "Text", true), Ui.Text(details, 12, "Text2"));
        if (a.Place.Length > 0) info.Children.Add(Ui.Text(a.Place, 12, "Text2"));
        if (a.Note.Length > 0 && edit is not null) info.Children.Add(Ui.Text(a.Note, 12, "Text3"));
        if (edit is null) return Ui.Card(Ui.Bar(Ui.Glyph(Glyphs.Calendar, 14, past ? "Text3" : "AccentText"), info, null));

        if (_asking == o)
        {
            var ask = Ui.Row(
                Ui.Btn("Nur diesen", () => { _asking = null; app.Store.SkipOccurrence(o); }),
                Ui.Btn("Ganze Serie", () => { _asking = null; app.Store.RemoveAppointment(a); }),
                Ui.Btn("Behalten", () => { _asking = null; app.Touch(); }));
            foreach (Button b in ask.Children) b.Margin = new Thickness(0, 0, 6, 0);
            ask.Margin = new Thickness(0, 8, 0, 2);
            info.Children.Add(Ui.Text("Welche Termine löschen?", 12, "Warn"));
            info.Children.Add(ask);
            return Ui.Card(info);
        }
        var buttons = Ui.Row(Ui.IconBtn(Glyphs.Edit, "Bearbeiten", edit), Ui.IconBtn(Glyphs.Delete, "Löschen", () =>
        {
            if (a.Series == Series.None) app.Store.RemoveAppointment(a);
            else { _asking = o; app.Touch(); }
        }));
        return Ui.Card(Ui.Bar(Ui.Glyph(Glyphs.Calendar, 14, past ? "Text3" : "AccentText"), info, buttons));
    }
}
