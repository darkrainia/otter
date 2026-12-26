using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OtterBuddy.Core.Sync;
using QRCoder;

namespace OtterBuddy.Modules;

/// <summary>Handy koppeln: Projekt-ID, Regeln, Verbindungstest, QR-Code.</summary>
sealed class PhoneModule(App app) : Module(app)
{
    internal const string Download = "https://github.com/darkrainia/otter/releases/latest";
    StackPanel _root = null!;
    TextBlock? _status;
    TextBox? _project;
    string? _shown;
    bool _reveal, _asking;

    public override string Id => "handy";
    public override string Title => "Handy";
    public override string Sub => "Dieselben Einträge auf PC und Handy.";
    public override string Glyph => Glyphs.Phone;
    public override string? Badge => App.Sync.Paired && App.Sync.Error is not null ? "!" : null;

    public override FrameworkElement Open()
    {
        _root = new StackPanel();
        (_shown, _reveal, _asking) = (null, false, false);
        return _root;
    }

    public override void Refresh()
    {
        var view = $"{App.Sync.Pairing?.Vault} {App.Sync.LastOk is not null} {_reveal} {_asking}";
        if (view != _shown)
        {
            _shown = view;
            _root.Children.Clear();
            _status = null;
            if (!App.Sync.Paired) Setup(); else if (App.Sync.LastOk is null) Rules(); else Connected();
        }
        if (_status is null) return;
        _status.Text = App.Sync.Error?.Message ?? (App.Sync.LastOk is { } t ? $"Zuletzt abgeglichen: {t:HH:mm:ss}" : "Noch nicht verbunden.");
        _status.Foreground = Ui.B(App.Sync.Error is null ? "Text2" : "Warn");
    }

    void Add(UIElement e, double top = 0)
    {
        if (e is FrameworkElement f && top > 0) f.Margin = new Thickness(0, top, 0, 0);
        _root.Children.Add(e);
    }

    static void Browse(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    void Setup()
    {
        Add(Ui.Text("Der Abgleich läuft über dein eigenes, kostenloses Firebase-Projekt. Alles wird vorher auf deinem Gerät verschlüsselt."));
        Add(Ui.Section("Schritt 1: Projekt anlegen"));
        Add(Ui.Text("Projekt erstellen, dann „Firestore Database“ öffnen und eine Datenbank anlegen (Berlin oder Frankfurt, Produktionsmodus, ID „(default)“).", 12.5, "Text2"));
        var open = Ui.Btn("Firebase öffnen", () => Browse("https://console.firebase.google.com"));
        open.HorizontalAlignment = HorizontalAlignment.Left;
        Add(open, 8);
        Add(Ui.Section("Schritt 2: Projekt-ID eintragen"));
        var error = Ui.Text("Steht in den Projekteinstellungen, zum Beispiel otter-buddy-1a2b3.", 12, "Text3");
        void Next()
        {
            var id = _project!.Text.Trim();
            if (Pairing.IsProjectId(id)) { App.Sync.Pair(Pairing.Create(id)); App.SyncSoon(0); return; }
            error.Text = "Das sieht nicht nach einer Projekt-ID aus. Sie besteht aus Kleinbuchstaben, Ziffern und Bindestrichen.";
            error.Foreground = Ui.B("Danger");
        }
        _project = Ui.Field("Projekt-ID", Next);
        Add(Ui.Bar(null, _project, Ui.Btn("Weiter", Next, true), 8));
        Add(error, 6);
    }

    void Rules()
    {
        var p = App.Sync.Pairing!;
        Add(Ui.Text($"Projekt {p.Project}", 13, "Text", true));
        Add(Ui.Section("Schritt 3: Regeln einfügen"));
        Add(Ui.Text("In Firebase unter „Firestore Database“ den Reiter „Regeln“ öffnen, den Text dort komplett ersetzen und auf „Veröffentlichen“ klicken.", 12.5, "Text2"));
        var box = new TextBox
        {
            Text = p.Rules, IsReadOnly = true, Style = Ui.Res<Style>("Field"), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 11,
            TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        };
        Add(box, 8);
        TextBlock done = Ui.Text("", 12, "Ok");
        done.Margin = new Thickness(10, 0, 0, 0);
        Add(Ui.Row(Ui.Btn("Regeln kopieren", () =>
        {
            try { Clipboard.SetText(p.Rules); done.Text = "Kopiert."; }
            catch (System.Runtime.InteropServices.COMException) { done.Text = "Die Zwischenablage ist gerade belegt, bitte nochmal."; }
        }, true), done), 8);
        ((FrameworkElement)_root.Children[^1]).HorizontalAlignment = HorizontalAlignment.Left;
        Add(Ui.Section("Schritt 4: Verbindung testen"));
        _status = Ui.Text("");
        Add(Ui.Card(Ui.Bar(null, _status, Ui.Btn("Jetzt testen", () => App.SyncSoon(0), true))));
        Add(Ui.Text("Neue Regeln brauchen manchmal eine Minute, bis sie gelten.", 12, "Text3"));
        Add(Other(), 14);
    }

    Button Other()
    {
        var b = Ui.Btn("Andere Projekt-ID eingeben", App.Sync.Unpair);
        b.HorizontalAlignment = HorizontalAlignment.Left;
        return b;
    }

    void Connected()
    {
        _status = Ui.Text("", 12, "Text2");
        Add(Ui.Card(Ui.Bar(Ui.Glyph(Glyphs.Check, 14, "Ok"), Ui.Col(Ui.Text("Verbunden", 13, "Text", true), _status), Ui.Btn("Jetzt abgleichen", () => App.SyncSoon(0)))));
        Add(Ui.Section("Handy hinzufügen"));
        Add(Ui.Text("Otter-App auf dem Handy installieren (.apk aus dem neuesten Release), dort „Mit PC verbinden“ antippen und diesen Code scannen.", 12.5, "Text2"));
        var get = Ui.Btn("Download-Seite öffnen", () => Browse(Download));
        get.Margin = new Thickness(0, 0, 8, 0);
        var row = Ui.Row(get, Ui.Btn(_reveal ? "Code verbergen" : "Code anzeigen", () => { _reveal = !_reveal; Refresh(); }, !_reveal));
        Add(row, 8);
        if (_reveal)
        {
            Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Padding = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Left, Child = Qr(App.Sync.Pairing!.Code) }, 10);
            var copy = Ui.Btn("Als Text kopieren", () => { try { Clipboard.SetText(App.Sync.Pairing!.Code); } catch (System.Runtime.InteropServices.COMException) { } });
            copy.HorizontalAlignment = HorizontalAlignment.Left;
            Add(copy, 8);
            Add(Ui.Text("Dieser Code ist der Schlüssel zu deinen Einträgen. Zeig ihn niemandem, auch nicht im Stream.", 12, "Warn"), 6);
        }
        Add(Ui.Section("Trennen"));
        if (_asking)
        {
            var yes = Ui.Btn("Ja, trennen", App.Sync.Unpair);
            yes.Margin = new Thickness(0, 0, 8, 0);
            Add(Ui.Text("Deine Einträge bleiben auf beiden Geräten, werden aber nicht mehr abgeglichen. Danach brauchst du neue Regeln und einen neuen Code.", 12.5, "Warn"));
            Add(Ui.Row(yes, Ui.Btn("Abbrechen", () => { _asking = false; Refresh(); })), 8);
        }
        else
        {
            var off = Ui.Btn("Abgleich beenden", () => { _asking = true; Refresh(); });
            off.HorizontalAlignment = HorizontalAlignment.Left;
            Add(off);
        }
    }

    internal void Reveal() { _reveal = true; Refresh(); }

    static FrameworkElement Qr(string text)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var m = data.ModuleMatrix;
        var g = new StreamGeometry();
        using (var c = g.Open())
            for (var y = 0; y < m.Count; y++)
                for (var x = 0; x < m.Count; x++)
                    if (m[y][x])
                    {
                        c.BeginFigure(new Point(x, y), true, true);
                        c.PolyLineTo([new Point(x + 1, y), new Point(x + 1, y + 1), new Point(x, y + 1)], false, false);
                    }
        g.Freeze();
        var path = new System.Windows.Shapes.Path { Data = g, Fill = Brushes.Black, Width = m.Count, Height = m.Count, SnapsToDevicePixels = true };
        RenderOptions.SetEdgeMode(path, EdgeMode.Aliased);
        path.LayoutTransform = new ScaleTransform(4, 4);
        return path;
    }
}
