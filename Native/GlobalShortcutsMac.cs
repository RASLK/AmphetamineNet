using System.Runtime.InteropServices;
using AmphetamineNet.Services;

namespace AmphetamineNet.Native;

internal sealed class GlobalShortcutsMac(Action<GlobalShortcut> activated) : IGlobalShortcutRegistration
{
    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";
    private const uint KeyboardEventClass = 0x6B657962; // 'keyb'
    private const uint HotKeyPressed = 5;
    private const uint HotKeyReleased = 6;
    private const uint DirectObject = 0x2D2D2D2D; // '----'
    private const uint HotKeyIdType = 0x686B6964; // 'hkid'
    private const uint Signature = 0x416D704E; // 'AmpN'
    private const uint Exclusive = 1;
    private const int HotKeyExists = -9878;
    private const int EventNotHandled = -9874;
    private const uint Command = 1u << 8;
    private const uint Shift = 1u << 9;
    private const uint Option = 1u << 11;
    private const uint KeyA = 0x00; // kVK_ANSI_A
    private const uint KeyE = 0x0E; // kVK_ANSI_E

    private static readonly EventHandlerProc EventHandler = OnHotKeyEvent;
    private static readonly EventType[] HotKeyEvents =
    [
        new(KeyboardEventClass, HotKeyPressed),
        new(KeyboardEventClass, HotKeyReleased)
    ];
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
    private bool _toggleHeld;
    private bool _extendHeld;

    public ShortcutRegistrationFailure? Register(GlobalShortcut shortcut)
    {
        if (_handler == 0 && InstallHandler() is { } failure)
        {
            return failure;
        }

        return shortcut switch
        {
            GlobalShortcut.Toggle => Register(KeyA, _toggleId, "A", out _toggle),
            GlobalShortcut.Extend => Register(KeyE, _extendId, "E", out _extend),
            _ => throw new ArgumentOutOfRangeException(nameof(shortcut))
        };
    }

    private ShortcutRegistrationFailure? InstallHandler()
    {
        if (s_active is not null)
        {
            return new("macOS shortcut handler already installed");
        }

        // The dispatcher handles hotkey events for an AppKit app even without a key window.
        _target = GetEventDispatcherTarget();
        if (_target == 0)
        {
            return new(nameof(GetEventDispatcherTarget));
        }

        int status = InstallEventHandler(_target, EventHandler, (nuint)HotKeyEvents.Length, HotKeyEvents, 0, out _handler);
        if (status != 0 || _handler == 0)
        {
            _handler = 0;
            return new(nameof(InstallEventHandler), status);
        }

        s_active = this;
        return null;
    }

    private ShortcutRegistrationFailure? Register(uint key, uint id, string name, out nint handle)
    {
        var hotKey = new EventHotKeyId(Signature, id);
        int status = RegisterEventHotKey(key, Command | Option | Shift, hotKey, _target, Exclusive, out handle);
        if (status == 0 && handle != 0)
        {
            return null;
        }

        handle = 0;
        return new($"{nameof(RegisterEventHotKey)} ({name})", status, status == HotKeyExists);
    }

    private static int OnHotKeyEvent(nint handlerCall, nint carbonEvent, nint userData)
    {
        if (s_active is not { } active
            || GetEventParameter(carbonEvent, DirectObject, HotKeyIdType, 0, 8, 0, out var hotKey) != 0
            || hotKey.Signature != Signature)
        {
            return EventNotHandled;
        }

        uint kind = GetEventKind(carbonEvent);
        if (kind is not (HotKeyPressed or HotKeyReleased))
        {
            return EventNotHandled;
        }

        if (hotKey.Id == active._toggleId)
        {
            active.HandleKeyState(GlobalShortcut.Toggle, kind == HotKeyPressed);
            return 0;
        }

        if (hotKey.Id == active._extendId)
        {
            active.HandleKeyState(GlobalShortcut.Extend, kind == HotKeyPressed);
            return 0;
        }

        return EventNotHandled;
    }

    internal void HandleKeyState(GlobalShortcut shortcut, bool pressed)
    {
        // Carbon has no registration flag to disable repeated presses.
        ref bool held = ref (shortcut == GlobalShortcut.Toggle ? ref _toggleHeld : ref _extendHeld);
        bool firstPress = pressed && !held;
        held = pressed;
        if (firstPress)
        {
            _activated(shortcut);
        }
    }

    public void Dispose()
    {
        if (ReferenceEquals(s_active, this))
        {
            s_active = null;
        }

        _toggleHeld = _extendHeld = false;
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
    private static extern nint GetEventDispatcherTarget();

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern int InstallEventHandler(nint target, EventHandlerProc handler, nuint count,
        [In] EventType[] eventTypes, nint userData, out nint handlerReference);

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

    [DllImport(Carbon, ExactSpelling = true)]
    private static extern uint GetEventKind(nint carbonEvent);
}
