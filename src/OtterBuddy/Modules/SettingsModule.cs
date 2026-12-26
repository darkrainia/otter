using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace OtterBuddy.Modules;

sealed class SettingsModule(App app) : Module(app)
{
    TextBlock _update = null!;
    ContentControl _updateBtn = null!;

    public override string Id => "einstellungen";
    public override string Title => "Einstellungen";
    public override string Sub => "Alles bleibt lokal auf deinem PC.";
    public override string Glyph => Glyphs.Gear;

    public override FrameworkElement Open()
    {
        var s = Store.Settings;
        _update = Ui.Text("", 12, "Text2");
        _updateBtn = new ContentControl { Focusable = false, VerticalAlignment = VerticalAlignment.Center };

        static Border Line(string title, UIElement sub, UIElement control) =>
            Ui.Card(Ui.Bar(null, Ui.Col(Ui.Text(title, 13, "Text", true), sub), control));

        return Ui.Col(
            Line("Mit Windows starten", Ui.Text("Der Otter ist nach dem Anmelden gleich da.", 12, "Text2"), Ui.Toggle("Mit Windows starten", s.Autostart, on =>
            {
                s.Autostart = on;
                Native.SetAutostart(on);
                Store.Save();
            })),
            LeadCard(),
            Line("Größe", Ui.Text("Wie viel Platz der Otter bekommt.", 12, "Text2"),
                Ui.Segments([(110, "Klein"), (150, "Mittel"), (210, "Groß")], s.OtterWidth, App.Resize)),
            Line("Gespeicherte Daten", Ui.Text("Eine JSON-Datei in deinem Benutzerordner.", 12, "Text2"), Ui.Btn("Ordner öffnen", () =>
            {
                Directory.CreateDirectory(App.DataFolder);
                Process.Start(new ProcessStartInfo(App.DataFolder) { UseShellExecute = true });
            })),
            Line($"Version {Updater.CurrentVersion}", _update, _updateBtn));
    }

    Border LeadCard()
    {
        var s = Store.Settings;
        LeadPicker? lead = null;
        lead = new LeadPicker(s.DefaultLeadMinutes, () =>
        {
            if (lead is null || !lead.TryRead(out var m)) return;
            s.DefaultLeadMinutes = m;
            Store.Save();
        });
        lead.View.Margin = new Thickness(0, 8, 0, 4);
        return Ui.Card(Ui.Col(Ui.Text("Erinnerung bei neuen Terminen", 13, "Text", true),
            Ui.Text("Nur die Vorgabe. Bei jedem Termin kannst du sie ändern.", 12, "Text2"), lead.View));
    }

    public override void Refresh()
    {
        var u = App.Updater;
        _update.Text = Store.SaveError is { } err ? $"Speichern klappt gerade nicht: {err}" : u.Status;
        _updateBtn.Content = u.ReadyVersion is null
            ? Ui.Btn("Nach Updates suchen", App.CheckUpdates)
            : Ui.Btn("Neu starten", u.RestartNow, true);
    }
}
