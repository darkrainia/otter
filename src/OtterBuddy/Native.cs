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
