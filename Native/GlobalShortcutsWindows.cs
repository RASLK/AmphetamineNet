using System.Runtime.InteropServices;
using AmphetamineNet.Services;

namespace AmphetamineNet.Native;

internal sealed class GlobalShortcutsWindows(Action<GlobalShortcut> activated) : IGlobalShortcutRegistration
{
    private const string WindowClassName = "AmphetamineNet.GlobalShortcuts";
    private const uint HotKeyMessage = 0x0312; // WM_HOTKEY
    private const uint Alt = 0x0001;
    private const uint Control = 0x0002;
    private const uint Shift = 0x0004;
    private const uint NoRepeat = 0x4000;
    private const int ToggleId = 1;
    private const int ExtendId = 2;
    private static readonly nint MessageOnlyParent = -3; // HWND_MESSAGE

    private static readonly WindowProc WindowHandler = OnWindowMessage;
    private static GlobalShortcutsWindows? s_active;

    private readonly Action<GlobalShortcut> _activated = activated;
    private nint _module;
    private ushort _classAtom;
    private nint _window;
    private bool _toggle;
    private bool _extend;

    public bool TryRegister(GlobalShortcut shortcut)
    {
        if (_window == 0 && !TryCreateWindow())
        {
            return false;
        }

        const uint modifiers = Alt | Control | Shift | NoRepeat;
        return shortcut switch
        {
            GlobalShortcut.Toggle => _toggle = RegisterHotKey(_window, ToggleId, modifiers, 'A'),
            GlobalShortcut.Extend => _extend = RegisterHotKey(_window, ExtendId, modifiers, 'E'),
            _ => false
        };
    }

    private bool TryCreateWindow()
    {
        if (s_active is not null)
        {
            return false;
        }

        _module = GetModuleHandleW(null);
        if (_module == 0)
        {
            return false;
        }

        var windowClass = new WindowClass
        {
            Procedure = Marshal.GetFunctionPointerForDelegate(WindowHandler),
            Instance = _module,
            ClassName = WindowClassName
        };
        _classAtom = RegisterClassW(in windowClass);
        if (_classAtom == 0)
        {
            return false;
        }

        // The message-only window remains available when the tray panel is closed or hidden.
        _window = CreateWindowExW(0, _classAtom, null, 0, 0, 0, 0, 0, MessageOnlyParent, 0, _module, 0);
        if (_window == 0)
        {
            return false;
        }

        s_active = this;
        return true;
    }

    private static nint OnWindowMessage(nint window, uint message, nuint wParam, nint lParam)
    {
        if (message == HotKeyMessage && s_active is { } active && window == active._window)
        {
            switch (wParam)
            {
                case ToggleId:
                    active._activated(GlobalShortcut.Toggle);
                    return 0;
                case ExtendId:
                    active._activated(GlobalShortcut.Extend);
                    return 0;
            }
        }

        return DefWindowProcW(window, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (ReferenceEquals(s_active, this))
        {
            s_active = null;
        }

        if (_window != 0)
        {
            nint window = _window;
            _window = 0;
            if (_extend && !UnregisterHotKey(window, ExtendId))
            {
                AppLog.Write("Could not unregister the Windows extend shortcut.");
            }

            if (_toggle && !UnregisterHotKey(window, ToggleId))
            {
                AppLog.Write("Could not unregister the Windows toggle shortcut.");
            }

            if (!DestroyWindow(window))
            {
                AppLog.Write("Could not destroy the Windows shortcut message window.");
            }
        }

        if (_classAtom != 0)
        {
            ushort classAtom = _classAtom;
            _classAtom = 0;
            if (!UnregisterClassW(classAtom, _module))
            {
                AppLog.Write("Could not unregister the Windows shortcut window class.");
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public nint Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public nint MenuName;
        public string ClassName;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProc(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint GetModuleHandleW(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern ushort RegisterClassW(in WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateWindowExW(uint exStyle, nint classAtom, string? windowName, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint DefWindowProcW(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterClassW(nint classAtom, nint instance);
}
