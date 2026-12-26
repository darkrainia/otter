using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace OtterBuddy;

/// <summary>Alles, was direkt mit Windows spricht.</summary>
static class Native
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppName = "OtterBuddy";

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr h, ref MONITORINFO mi);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);

    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int Size, Flags; public IntPtr Handle; public POINT Pos; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO ci);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int max);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);

    /// <summary>Hat ein Programm die Maus versteckt? Das machen Spiele, solange man die Kamera steuert.</summary>
    public static bool CursorHidden()
    {
        var ci = new CURSORINFO { Size = Marshal.SizeOf<CURSORINFO>() };
        return GetCursorInfo(ref ci) && ci.Flags == 0;
    }

    /// <summary>Füllt das aktive Fenster rahmenlos genau den Bildschirm, auf dem w steht (Vollbild oder randlos)?</summary>
    public static bool FullscreenAppOver(Window w)
    {
        const int style = -16;
        const long caption = 0xC00000;
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || (GetWindowLongPtr(h, style).ToInt64() & caption) == caption) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassName(h, name, 64);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "XamlExplorerHostIslandWindow" or "ForegroundStaging") return false;
        var monitor = MonitorFromWindow(new WindowInteropHelper(w).Handle, 2);
        if (MonitorFromWindow(h, 2) != monitor) return false;
        var mi = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref mi) || !GetWindowRect(h, out var r)) return false;
        return r.L <= mi.Monitor.L && r.T <= mi.Monitor.T && r.R >= mi.Monitor.R && r.B >= mi.Monitor.B;
    }

    /// <summary>Durchlässig: Klicks und Mauszeiger gehören dann dem Fenster darunter.</summary>
    public static void SetClickThrough(Window w, bool on)
    {
        const int exStyle = -20;
        const long transparent = 0x20;
        var h = new WindowInteropHelper(w).Handle;
        if (h == IntPtr.Zero) return;
        var s = GetWindowLongPtr(h, exStyle).ToInt64();
        var n = on ? s | transparent : s & ~transparent;
        if (n != s) SetWindowLongPtr(h, exStyle, new IntPtr(n));
    }

    /// <summary>Wieder ganz nach vorne holen, ohne den Fokus zu nehmen.</summary>
    public static void BringToFront(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        if (h != IntPtr.Zero && w.IsVisible) SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    }

    static Matrix ToDip(Visual v) =>
        PresentationSource.FromVisual(v)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

    /// <summary>Mausposition in WPF-Einheiten.</summary>
    public static Point Cursor(Visual v)
    {
        GetCursorPos(out var p);
        return ToDip(v).Transform(new Point(p.X, p.Y));
    }

    /// <summary>Nutzbarer Bereich (ohne Taskleiste) des Bildschirms, der dem Punkt am nächsten ist.</summary>
    public static Rect WorkArea(Visual v, Point dip)
    {
        var toDip = ToDip(v);
        var toPx = toDip;
        toPx.Invert();
        var px = toPx.Transform(dip);
        var mi = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromPoint(new POINT { X = (int)px.X, Y = (int)px.Y }, 2), ref mi))
            return SystemParameters.WorkArea;
        return new Rect(toDip.Transform(new Point(mi.Work.L, mi.Work.T)), toDip.Transform(new Point(mi.Work.R, mi.Work.B)));
    }

    /// <summary>Aus Alt+Tab heraushalten; optional nie den Fokus klauen.</summary>
    public static void MakeOverlay(Window w, bool noActivate)
    {
        const int exStyle = -20;
        const long toolWindow = 0x80, noAct = 0x08000000;
        var h = new WindowInteropHelper(w).Handle;
        var s = GetWindowLongPtr(h, exStyle).ToInt64() | toolWindow | (noActivate ? noAct : 0);
        SetWindowLongPtr(h, exStyle, new IntPtr(s));
    }

    public static void SetAutostart(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue(AppName, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(AppName, false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }
}
