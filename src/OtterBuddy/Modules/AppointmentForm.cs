using System.Windows;
using System.Windows.Controls;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

/// <summary>Formular zum Anlegen und Bearbeiten eines Termins.</summary>
sealed class AppointmentForm
{
    readonly Store _store;
    readonly Appointment _item;
    readonly Action<bool> _done;
    readonly TextBox _title, _fromDate, _fromTime, _toDate, _toTime, _place, _note;
    readonly TextBlock _error, _preview;
    readonly LeadPicker _lead;
    bool _allDay;
    Series _series;
    DateTime _lastStart;

    public FrameworkElement View { get; }

    public AppointmentForm(Store store, Appointment a, Action<bool> done)
    {
        (_store, _item, _done) = (store, a, done);
        (_allDay, _series, _lastStart) = (a.AllDay, a.Series, a.Start);
        var isNew = !store.Data.Appointments.Contains(a);

        _title = Ui.Field("Was steht an?", Save);
        _title.Text = a.Title;
        (_fromDate, _fromTime) = Pair(a.Start);
        (_toDate, _toTime) = Pair(a.End);
        _place = Ui.Field("Ort (freiwillig)", Save);
        _place.Text = a.Place;
        _place.Margin = new Thickness(0, 8, 0, 8);
        _note = Ui.Field("Notiz (freiwillig)");
        _note.Text = a.Note;
        _note.AcceptsReturn = true;
        _note.TextWrapping = TextWrapping.Wrap;
        _note.MinHeight = 56;
        _error = Ui.Text("", 12, "Danger");
        _preview = Ui.Text("", 12, "Text2");
        _preview.Margin = new Thickness(2, 6, 0, 0);
        _lead = new LeadPicker(a.LeadMinutes, UpdatePreview);

        foreach (var f in new[] { _fromDate, _fromTime }) f.LostFocus += (_, _) => MoveEnd();
        foreach (var f in new[] { _fromDate, _fromTime, _toDate, _toTime }) f.TextChanged += (_, _) => UpdatePreview();

        var times = Ui.Row(_fromDate, _fromTime, Label("bis"), _toDate, _toTime);
        var allDay = Ui.Row(Ui.Toggle("Ganztägig", _allDay, on => { _allDay = on; ShowTimes(); UpdatePreview(); }), Label("Ganztägig"));
        allDay.HorizontalAlignment = HorizontalAlignment.Right;
        var when = Ui.Bar(null, times, allDay);
        when.Margin = new Thickness(0, 8, 0, 0);

        var cancel = Ui.Btn("Abbrechen", () => _done(false));
        cancel.Margin = new Thickness(0, 0, 8, 0);
        var actions = Ui.Bar(null, _error, Ui.Row(cancel, Ui.Btn(isNew ? "Termin anlegen" : "Änderung speichern", Save, true)));
        actions.Margin = new Thickness(0, 16, 0, 0);

        var root = Ui.Col(_title, when, _place, _note,
            Ui.Section("Wiederholung"),
            Ui.Segments([(Series.None, "Einmalig"), (Series.Weekly, "Wöchentlich"), (Series.Monthly, "Monatlich"), (Series.Yearly, "Jährlich")], _series, v => { _series = v; UpdatePreview(); }));
        if (!isNew && a.Series != Series.None) root.Children.Add(Ui.Empty("Änderungen gelten für die ganze Serie."));
        root.Children.Add(Ui.Section("Erinnerung"));
        root.Children.Add(_lead.View);
        root.Children.Add(_preview);
        root.Children.Add(actions);
        View = root;
        ShowTimes();
        UpdatePreview();
    }

    public void Focus() => _title.Dispatcher.BeginInvoke(() => { _title.Focus(); _title.CaretIndex = _title.Text.Length; }, System.Windows.Threading.DispatcherPriority.Input);

    (TextBox, TextBox) Pair(DateTime d)
    {
        var date = Ui.Field("TT.MM.JJJJ", Save);
        var time = Ui.Field("HH:MM", Save);
        (date.Width, time.Width) = (98, 60);
        time.Margin = new Thickness(5, 0, 0, 0);
        date.Text = Ui.Date(d);
        time.Text = $"{d:HH:mm}";
        return (date, time);
    }

    static TextBlock Label(string s)
    {
        var t = Ui.Text(s, 12.5, "Text2");
        t.Margin = new Thickness(8, 0, 8, 0);
        return t;
    }

    void ShowTimes()
    {
        foreach (var t in new[] { _fromTime, _toTime }) t.Visibility = _allDay ? Visibility.Collapsed : Visibility.Visible;
    }

    bool Read(TextBox date, TextBox time, out DateTime value)
    {
        value = default;
        if (!Ui.TryDate(date.Text, out var d)) return false;
        if (_allDay) { value = d; return true; }
        if (!Ui.TryTime(time.Text, out var t)) return false;
        value = d + t;
        return true;
    }

    /// <summary>Beginn verschoben: das Ende wandert mit.</summary>
    void MoveEnd()
    {
        if (!Read(_fromDate, _fromTime, out var from) || from == _lastStart) return;
        if (Read(_toDate, _toTime, out var to))
        {
            to += from - (_allDay ? _lastStart.Date : _lastStart);
            _toDate.Text = Ui.Date(to);
            if (!_allDay) _toTime.Text = $"{to:HH:mm}";
        }
        _lastStart = from;
    }

    void UpdatePreview()
    {
        if (_preview is null || _lead is null) return;
        _error.Text = "";
        if (!_lead.TryRead(out var lead)) { _preview.Text = ""; return; }
        if (lead is null) { _preview.Text = "Der Otter meldet sich nicht."; return; }
        if (!Read(_fromDate, _fromTime, out var from)) { _preview.Text = ""; return; }
        var at = new Occurrence(new Appointment { Start = from, End = from, AllDay = _allDay, LeadMinutes = lead }, from).RemindAt!.Value;
        _preview.Text = at > DateTime.Now ? $"Der Otter meldet sich {Ui.When(at)}."
            : _series != Series.None ? "Der Otter meldet sich bei jedem kommenden Termin."
            : (_allDay ? from.AddHours(9) : from) > DateTime.Now ? "Dafür ist es schon zu spät, der Otter meldet sich zum Beginn."
            : "Dieser Termin hat schon begonnen, der Otter meldet sich nicht.";
    }

    void Save()
    {
        MoveEnd();
        var title = _title.Text.Trim();
        if (title.Length == 0) { Fail("Wie soll der Termin heißen?", _title); return; }
        if (!Read(_fromDate, _fromTime, out var from)) { Fail("Beginn bitte so: 24.12.2026 und 18:30", _fromDate); return; }
        if (!Read(_toDate, _toTime, out var to)) { Fail("Ende bitte so: 24.12.2026 und 18:30", _toDate); return; }
        if (to < from) { Fail("Das Ende liegt vor dem Beginn.", _toDate); return; }
        if (!_lead.TryRead(out var lead)) { Fail("Die Erinnerung braucht eine Zahl.", _lead.Number); return; }
        // Eine Serie, die länger dauert als ihr Abstand, würde sich selbst überlappen.
        var max = _series switch { Series.Weekly => 7, Series.Monthly => 28, Series.Yearly => 365, _ => int.MaxValue };
        if ((to - from).TotalDays + (_allDay ? 1 : 0) > max) { Fail("Der Termin ist länger als sein Wiederholungsabstand.", _toDate); return; }

        (_item.Title, _item.Start, _item.End, _item.AllDay) = (title, from, to, _allDay);
        (_item.Place, _item.Note, _item.Series, _item.LeadMinutes) = (_place.Text.Trim(), _note.Text.Trim(), _series, lead);
        _store.SaveAppointment(_item);
        _done(true);
    }

    void Fail(string message, TextBox field)
    {
        _error.Text = message;
        field.Focus();
        field.SelectAll();
    }
}

/// <summary>Auswahl der Vorlaufzeit: feste Stufen oder eine eigene Zahl.</summary>
sealed class LeadPicker
{
    const int Own = -1, Never = -2;
    static readonly (int, string)[] Steps = [(Never, "Keine"), (0, "Zum Beginn"), (15, "15 Min."), (60, "1 Std."), (1440, "1 Tag"), (Own, "Eigene")];

    readonly StackPanel _own;
    readonly Action _changed;
    int _pick, _unit = 1;

    public TextBox Number { get; }
    public FrameworkElement View { get; }

    public LeadPicker(int? minutes, Action changed)
    {
        _changed = changed;
        var value = minutes ?? Never;
        _pick = Steps.Any(s => s.Item1 == value) ? value : Own;
        var shown = value > 0 ? value : 30;
        _unit = shown % 1440 == 0 ? 1440 : shown % 60 == 0 ? 60 : 1;
        Number = Ui.Field("Zahl");
        Number.Width = 58;
        Number.MaxLength = 4;
        Number.Text = (shown / _unit).ToString();
        Number.TextChanged += (_, _) => _changed();
        Number.Margin = new Thickness(0, 0, 8, 0);
        var after = Ui.Text("vorher", 12.5, "Text2");
        after.Margin = new Thickness(8, 0, 0, 0);
        _own = Ui.Row(Number, Ui.Segments([(1, "Minuten"), (60, "Stunden"), (1440, "Tage")], _unit, u => { _unit = u; _changed(); }), after);
        _own.Margin = new Thickness(0, 8, 0, 0);
        View = Ui.Col(Ui.Segments(Steps, _pick, p => { _pick = p; Show(); _changed(); if (p == Own) { Number.Focus(); Number.SelectAll(); } }), _own);
        Show();
    }

    void Show() => _own.Visibility = _pick == Own ? Visibility.Visible : Visibility.Collapsed;

    public bool TryRead(out int? minutes)
    {
        minutes = _pick switch { Never => null, Own => 0, _ => _pick };
        if (_pick != Own) return true;
        if (!int.TryParse(Number.Text.Trim(), out var n) || n < 0) return false;
        minutes = Math.Min(n * _unit, 365 * 1440);
        return true;
    }
}
