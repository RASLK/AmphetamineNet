using System.Runtime.InteropServices;
using Avalonia;

namespace AmphetamineNet.Native;

/// <summary>On Windows and X11 Avalonia forwards activation without the coordinates of the click.</summary>
internal static class TrayAnchor
{
    internal static PixelRect? AtPointer()
    {
        if (OperatingSystem.IsWindows() && GetCursorPos(out var point))
        {
            return new PixelRect(point.X, point.Y, 1, 1);
        }
        if (OperatingSystem.IsLinux())
        {
            try
            {
                var display = XOpenDisplay(0);
                if (display != 0)
                {
                    try
                    {
                        if (XQueryPointer(display, XDefaultRootWindow(display), out _, out _, out var x, out var y,
                                out _, out _, out _) != 0)
                        {
                            return new PixelRect(x, y, 1, 1);
                        }
                    }
                    finally
                    {
                        XCloseDisplay(display);
                    }
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // A desktop without Xlib keeps the regular accessible window.
            }
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("libX11.so.6")]
    private static extern nint XOpenDisplay(nint name);

    [DllImport("libX11.so.6")]
    private static extern nint XDefaultRootWindow(nint display);

    [DllImport("libX11.so.6")]
    private static extern int XQueryPointer(nint display, nint window, out nint root, out nint child,
        out int rootX, out int rootY, out int windowX, out int windowY, out uint mask);

    [DllImport("libX11.so.6")]
    private static extern int XCloseDisplay(nint display);
}
