using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace OtterBuddy;

/// <summary>Zeichnet die Würfel auf einer Fläche von 200 x 200.</summary>
static class DieArt
{
    public static readonly int[] All = [4, 6, 8, 10, 12, 20, 100];

    static Color Base(int sides) => (Color)ColorConverter.ConvertFromString(sides switch
    {
        4 => "#2E9E6B", 6 => "#D9534F", 8 => "#2F86D6", 10 => "#D9822B", 12 => "#C2489B", 20 => "#7A60D8", _ => "#4B5A6B",
    });

    /// <param name="x">Verschiebung zu Weiß (positiv) oder Schwarz (negativ), -1 bis 1.</param>
    static SolidColorBrush Shade(Color c, double x)
    {
        byte M(byte v) => (byte)(x >= 0 ? v + (255 - v) * x : v * (1 + x));
        return new SolidColorBrush(Color.FromRgb(M(c.R), M(c.G), M(c.B)));
    }

    public static (Grid Art, TextBlock Label) Build(int sides)
    {
        var c = Base(sides);
        var line = Shade(c, -.62);
        var g = new Grid { Width = 200, Height = 200 };
        void Face(double shade, string points, double stroke = 4) => g.Children.Add(new Polygon
        {
            Points = PointCollection.Parse(points), Fill = Shade(c, shade), Stroke = line, StrokeThickness = stroke, StrokeLineJoin = PenLineJoin.Round,
        });
        string Ring(int n, double r, double turn = 0) => string.Join(" ", Enumerable.Range(0, n).Select(i => P(r, turn + i * 360.0 / n)));
        static string P(double r, double deg) => FormattableString.Invariant($"{100 + r * Math.Sin(deg * Math.PI / 180):0.#},{100 - r * Math.Cos(deg * Math.PI / 180):0.#}");

        var at = new Point(100, 100);   // Mitte der Zahl
        switch (sides)
        {
            case 4:
                Face(0, "100,10 192,174 8,174", 8);
                Face(.16, "100,10 100,174 8,174", 0);
                Face(0, "100,10 156,150 44,150");
                at.Y = 118;
                break;
            case 6:
                Face(0, "20,60 62,18 182,18 182,138 140,180 20,180", 8);
                Face(.28, "20,60 62,18 182,18 140,60");
                Face(-.24, "140,60 182,18 182,138 140,180");
                Face(0, "20,60 140,60 140,180 20,180");
                at = new Point(80, 120);
                break;
            case 8:
                Face(0, "100,6 180,62 180,142 100,194 20,142 20,62", 8);
                Face(.24, "100,6 20,62 20,142");
                Face(.1, "100,6 180,62 180,142");
                Face(-.26, "20,142 180,142 100,194");
                Face(0, "100,6 180,142 20,142");
                at.Y = 104;
                break;
            case 10:
                Face(0, "100,6 190,86 190,116 100,194 10,116 10,86", 8);
                Face(.24, "100,6 10,86 10,116 44,112");
                Face(.1, "100,6 190,86 190,116 156,112");
                Face(-.26, "10,116 44,112 100,142 100,194");
                Face(-.36, "190,116 156,112 100,142 100,194");
                Face(0, "100,6 156,112 100,142 44,112");
                at.Y = 94;
                break;
            case 12:
                Face(0, Ring(10, 94), 8);
                for (var i = 0; i < 5; i++)
                    Face(new[] { .2, .02, -.28, -.2, .28 }[i], $"{P(58, i * 72)} {P(94, i * 72)} {P(94, i * 72 + 36)} {P(94, i * 72 + 72)} {P(58, i * 72 + 72)}");
                Face(0, Ring(5, 58));
                break;
            case 20:
                Face(0, Ring(6, 96), 8);
                Face(.24, "100,4 17,52 42,136 100,36");
                Face(.12, "100,4 183,52 158,136 100,36");
                Face(-.2, "17,52 17,148 42,136");
                Face(-.26, "183,52 183,148 158,136");
                Face(-.32, "17,148 42,136 158,136 183,148 100,196");
                Face(-.22, "42,136 158,136 100,196");
                Face(0, "100,36 158,136 42,136");
                at.Y = 104;
                break;
            default:
                Face(0, Ring(18, 95), 8);
                for (var i = 0; i < 6; i++)
                    Face(new[] { .2, .04, -.2, -.3, -.12, .3 }[i], $"{P(60, i * 60 + 30)} {P(95, i * 60 + 20)} {P(95, i * 60 + 40)} {P(95, i * 60 + 60)} {P(95, i * 60 + 80)} {P(60, i * 60 + 90)}");
                Face(0, Ring(6, 60, 30));
                break;
        }

        var label = new TextBlock
        {
            FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness((at.X - 100) * 2, (at.Y - 100) * 2 - 4, 0, 0),
        };
        if (at.X < 100) label.Margin = new Thickness(0, (at.Y - 100) * 2 - 4, (100 - at.X) * 2, 0);
        g.Children.Add(label);
        return (g, label);
    }

    public static void Write(TextBlock label, string text)
    {
        if (label.Text == text) return;
        label.Text = text;
        label.FontSize = text.Length switch { <= 2 => 54, 3 => 42, _ => 36 };
    }
}
