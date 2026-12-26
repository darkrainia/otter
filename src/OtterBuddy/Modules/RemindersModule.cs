using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using OtterBuddy.Core;

namespace OtterBuddy.Modules;

sealed class RemindersModule(App app) : Module(app)
{
    static readonly (Repeat, string)[] Repeats =
        [(Repeat.None, "Einmalig"), (Repeat.Daily, "Täglich"), (Repeat.Weekdays, "Mo bis Fr"), (Repeat.Weekly, "Wöchentlich")];

    TextBox _text = null!, _date = null!, _time = null!;
    TextBlock _error = null!;
    ContentControl _repeatHost = null!, _save = null!;
    StackPanel _list = null!;
    Repeat _repeat;
    Reminder? _editing;

    public override string Id => "erinnerungen";
    public override string Title => "Erinnerungen";
    public override string Sub => "Der Otter meldet sich zur eingestellten Zeit.";
    public override string Glyph => Glyphs.Bell;
    public override string? Badge => Store.Data.Reminders.Count is > 0 and var n ? n.ToString() : null;

    public static string Suffix(Repeat r) => r switch
    {
        Repeat.Daily => ", täglich",
        Repeat.Weekdays => ", Mo bis Fr",
        Repeat.Weekly => ", wöchentlich",
        _ => "",
    };

    public override FrameworkElement Open()
    {
        _text = Ui.Field("Woran soll ich dich erinnern?", Submit);
        _date = Ui.Field("TT.MM.JJJJ", Submit);
        _time = Ui.Field("HH:MM", Submit);
        _date.Width = 112;
        _time.Width = 70;
        _time.Margin = new Thickness(8, 0, 8, 0);
        _repeatHost = new ContentControl { Focusable = false };
        _save = new ContentControl { Focusable = false, HorizontalAlignment = HorizontalAlignment.Right };
        _error = Ui.Text("", 12, "Danger");
        _error.Margin = new Thickness(2, 6, 0, 0);
        _list = new StackPanel();
        Load(null);

        var second = Ui.Row(_date, _time, _repeatHost);
        second.Margin = new Thickness(0, 8, 0, 8);
        return Ui.Col(_text, second, Ui.Bar(null, _error, _save), _list);
    }

    public override void Focus() => _text.Focus();

    void Load(Reminder? r)
    {
        _editing = r;
        var at = r?.Due ?? DateTime.Now.AddHours(1);
        _text.Text = r?.Text ?? "";
        _date.Text = at.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        _time.Text = r is null ? at.ToString("HH", CultureInfo.InvariantCulture) + ":00" : at.ToString("HH:mm", CultureInfo.InvariantCulture);
        _repeat = r?.Repeat ?? Repeat.None;
        _repeatHost.Content = Ui.Segments(Repeats, _repeat, v => _repeat = v);
        var save = Ui.Btn(r is null ? "Erinnerung anlegen" : "Änderung speichern", Submit, true);
        if (r is null) _save.Content = save;
        else
        {
            var cancel = Ui.Btn("Abbrechen", () => Load(null));
            cancel.Margin = new Thickness(0, 0, 8, 0);
            _save.Content = Ui.Row(cancel, save);
        }
        _error.Text = "";
    }

    void Submit()
    {
        var text = _text.Text.Trim();
        if (text.Length == 0) { Fail("Schreib noch dazu, woran ich dich erinnern soll.", _text); return; }
        if (!DateTime.TryParseExact(_date.Text.Trim(), ["d.M.yyyy", "d.M.yy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        { Fail("Das Datum bitte so: 24.12.2026", _date); return; }
        if (!DateTime.TryParseExact(_time.Text.Trim(), ["H:mm", "H.mm", "%H"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        { Fail("Die Uhrzeit bitte so: 18:30", _time); return; }
        var due = day.Date + time.TimeOfDay;
        if (due <= DateTime.Now)
        {
            if (_repeat == Repeat.None) { Fail("Dieser Zeitpunkt ist schon vorbei.", _time); return; }
            while (due <= DateTime.Now) due = Core.Store.Next(due, _repeat);
        }

        // Kann inzwischen gelöscht worden sein, dann als neue anlegen.
        if (_editing is { } r && Store.Data.Reminders.Contains(r))
        {
            (r.Text, r.Due, r.Repeat, r.SnoozedUntil) = (text, due, _repeat, null);
            Store.Save();
        }
        else Store.AddReminder(text, due, _repeat);
        Load(null);
        _text.Focus();
    }

    void Fail(string message, TextBox field)
    {
        _error.Text = message;
        field.Focus();
        field.SelectAll();
    }

    public override void Refresh()
    {
        _list.Children.Clear();
        _list.Children.Add(Ui.Section("Geplant"));
        if (Store.Data.Reminders.Count == 0) _list.Children.Add(Ui.Empty("Noch keine Erinnerungen."));
        foreach (var r in Store.Data.Reminders.OrderBy(r => r.NextAt))
            _list.Children.Add(Card(App, r, () => { Load(r); _text.Focus(); }));
    }

    public static Border Card(App app, Reminder r, Action? edit)
    {
        var overdue = r.NextAt <= DateTime.Now;
        var when = r.SnoozedUntil is { } s && !overdue ? $"schlummert bis {s:HH:mm}" : Ui.When(r.NextAt) + Suffix(r.Repeat);
        var info = Ui.Col(Ui.Text(r.Text, 13, "Text", true), Ui.Text(when, 12, overdue ? "Warn" : "Text2"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        if (overdue) buttons.Children.Add(Ui.Btn("Erledigt", () => { app.Otter.Celebrate(); app.Store.CompleteReminder(r); }, true));
        if (edit is not null) buttons.Children.Add(Ui.IconBtn(Glyphs.Edit, "Bearbeiten", edit));
        buttons.Children.Add(Ui.IconBtn(Glyphs.Delete, "Löschen", () => app.Store.RemoveReminder(r)));
        return Ui.Card(Ui.Bar(Ui.Glyph(r.Repeat == Repeat.None ? Glyphs.Bell : Glyphs.Repeat, 14, overdue ? "Warn" : "Text2"), info, buttons));
    }
}
