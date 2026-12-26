using System.Runtime.InteropServices;
using AmphetamineNet.Services;

namespace AmphetamineNet.Native;

internal sealed class GlobalShortcutsMac(Action<GlobalShortcut> activated) : IGlobalShortcutRegistration
{
    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";
    private const uint KeyboardEventClass = 0x6B657962; // 'keyb'
    private const uint HotKeyPressed = 5;
    private const uint DirectObject = 0x2D2D2D2D; // '----'
    private const uint HotKeyIdType = 0x686B6964; // 'hkid'
    private const uint Signature = 0x416D704E; // 'AmpN'
    private const uint Exclusive = 1;
    private const int EventNotHandled = -9874;
    private const uint Command = 1u << 8;
    private const uint Shift = 1u << 9;
    private const uint Option = 1u << 11;
    private const uint KeyA = 0x00; // kVK_ANSI_A
    private const uint KeyE = 0x0E; // kVK_ANSI_E

    private static readonly EventHandlerProc EventHandler = OnHotKeyPressed;
    private static GlobalShortcutsMac? s_active;
    private static uint s_lastId;

    private readonly Action<GlobalShortcut> _activated = activated;
    // Distinct IDs keep delayed events from an old registration from reaching a new one.
    private readonly uint _toggleId = unchecked(++s_lastId);
    private readonly uint _extendId = unchecked(++s_lastId);
    private nint _target;
    private nint _handler;
    private nint _toggle;
    private nint _extend;

    public bool TryRegister(GlobalShortcut shortcut)
    {
        if (_handler == 0 && !TryInstallHandler())
        {
            return false;
        }

        return shortcut switch
        {
            GlobalShortcut.Toggle => TryRegister(KeyA, _toggleId, out _toggle),
            GlobalShortcut.Extend => TryRegister(KeyE, _extendId, out _extend),
            _ => false
        };
    }

    private bool TryInstallHandler()
    {
        if (s_active is not null)
        {
            return false;
        }

        _target = GetApplicationEventTarget();
        var eventType = new EventType(KeyboardEventClass, HotKeyPressed);
        if (_target == 0 || InstallEventHandler(_target, EventHandler, 1, in eventType, 0, out _handler) != 0)
        {
            _handler = 0;
            return false;
        }

        s_active = this;
        return true;
    }

    private bool TryRegister(uint key, uint id, out nint handle)
    {
        var hotKey = new EventHotKeyId(Signature, id);
        if (RegisterEventHotKey(key, Command | Option | Shift, hotKey, _target, Exclusive, out handle) == 0)
        {
            return handle != 0;
        }

        handle = 0;
        return false;
    }

    private static int OnHotKeyPressed(nint handlerCall, nint carbonEvent, nint userData)
    {
        if (s_active is not { } active
            || GetEventParameter(carbonEvent, DirectObject, HotKeyIdType, 0, 8, 0, out var hotKey) != 0
            || hotKey.Signature != Signature)
        {
            return EventNotHandled;
        }

        if (hotKey.Id == active._toggleId)
        {
            active._activated(GlobalShortcut.Toggle);
            return 0;
        }

        if (hotKey.Id == active._extendId)
        {
            active._activated(GlobalShortcut.Extend);
            return 0;
        }

        return EventNotHandled;
    }

    public void Dispose()
    {
        if (ReferenceEquals(s_active, this))
        {
            s_active = null;
        }

        Unregister(ref _extend);
        Unregister(ref _toggle);
        if (_handler != 0)
        {
            nint handler = _handler;
            _handler = 0;
            if (RemoveEventHandler(handler) != 0)
            {
                AppLog.Write("Could not remove the macOS shortcut handler.");
            }
        }
    }

    private static void Unregister(ref nint handle)
    {
        if (handle == 0)
        {
            return;
        }

        nint registered = handle;
        handle = 0;
        if (UnregisterEventHotKey(registered) != 0)
        {
            AppLog.Write("Could not unregister a macOS shortcut.");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct EventType(uint eventClass, uint kind)
    {
        public readonly uint Class = eventClass;
        public readonly uint Kind = kind;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct EventHotKeyId(uint signature, uint id)
    {
        public readonly uint Signature = signature;
        public readonly uint Id = id;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EventHandlerProc(nint handlerCall, nint carbonEvent, nint userData);

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern nint GetApplicationEventTarget();

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern int InstallEventHandler(nint target, EventHandlerProc handler, nuint count,
        in EventType eventType, nint userData, out nint handlerReference);

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern int RemoveEventHandler(nint handler);

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern int RegisterEventHotKey(uint key, uint modifiers, EventHotKeyId hotKeyId,
        nint target, uint options, out nint hotKey);

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern int UnregisterEventHotKey(nint hotKey);

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern int GetEventParameter(nint carbonEvent, uint name, uint type, nint actualType,
        nuint bufferSize, nint actualSize, out EventHotKeyId hotKey);
}
