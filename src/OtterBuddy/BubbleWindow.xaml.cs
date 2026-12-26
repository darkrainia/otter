using System.Windows;
using System.Windows.Controls;

namespace OtterBuddy;

sealed record BubbleButton(string Text, Action Run, bool Primary = false);

/// <param name="Tag">Kennung, z. B. die Id der Erinnerung.</param>
/// <param name="Seconds">Schließt sich nach dieser Zeit von selbst (0 = bleibt).</param>
sealed record Speech(string Head, string Body, BubbleButton[] Buttons, object? Tag = null, int Seconds = 0, bool CanClose = true);

public partial class BubbleWindow : Window
{
    Rect _anchor;
    internal Speech? Current { get; private set; }
    DateTime _until;

    public BubbleWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Native.MakeOverlay(this, true);
        SizeChanged += (_, _) => Place();
        CloseBtn.Click += (_, _) => Dismiss();
    }

    internal void Say(Speech s, Rect anchor)
    {
        Current = s;
        _anchor = anchor;
        _until = s.Seconds > 0 ? DateTime.Now.AddSeconds(s.Seconds) : DateTime.MaxValue;
        Head.Text = s.Head;
        Body.Text = s.Body;
        Body.Visibility = s.Body.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CloseBtn.Visibility = s.CanClose ? Visibility.Visible : Visibility.Collapsed;
        Buttons.Children.Clear();
        Buttons.Visibility = s.Buttons.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var b in s.Buttons)
        {
            var btn = new Button { Content = b.Text, Style = (Style)FindResource(b.Primary ? "BubbleBtnPrimary" : "BubbleBtn") };
            btn.Click += (_, _) => { Dismiss(); b.Run(); };
            Buttons.Children.Add(btn);
        }
        if (!IsVisible) Show();
        UpdateLayout();
        Place();
    }

    public void Dismiss()
    {
        Current = null;
        Hide();
    }

    public void Tick() { if (Current is not null && DateTime.Now > _until && !IsMouseOver) Dismiss(); }

    public void MoveTo(Rect anchor) { _anchor = anchor; Place(); }

    /// <summary>Über dem Otter; ist dort kein Platz, daneben.</summary>
    void Place()
    {
        if (Current is null || ActualWidth == 0) return;
        var mid = _anchor.X + _anchor.Width / 2;
        var area = Native.WorkArea(this, new Point(mid, _anchor.Y + _anchor.Height / 2));
        var left = Math.Clamp(mid - ActualWidth / 2, area.Left + 6, Math.Max(area.Left + 6, area.Right - ActualWidth - 6));
        var top = _anchor.Y - ActualHeight - 2;
        var above = top >= area.Top;
        if (!above)
        {
            left = _anchor.Right + 8 + ActualWidth < area.Right ? _anchor.Right + 8 : _anchor.X - ActualWidth - 8;
            top = Math.Max(area.Top + 6, _anchor.Y);
        }
        Pointer.Visibility = above ? Visibility.Visible : Visibility.Hidden;
        Pointer.Margin = new Thickness(Math.Clamp(mid - left - 11, 20, Math.Max(20, ActualWidth - 42)), -2.6, 0, 0);
        Left = left;
        Top = top;
    }
}
