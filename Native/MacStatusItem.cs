using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using AmphetamineNet.Services;

namespace AmphetamineNet.Native;

/// <summary>Owns the menu bar button on the macOS UI thread.</summary>
internal sealed class MacStatusItem : IDisposable
{
    private const string Library = "libamphetamine_status_item.dylib";
    private readonly ClickHandler _click;
    private readonly QuickClickHandler _quickClick;
    private readonly HoverHandler _hover;
    private readonly MotionHandler _motion;
    private nint _handle;
    private TrayFrame? _shownFrame;
    private string? _tooltip;
    private string? _timer;
    private bool _showTimer;

    internal event Action<bool>? HoverChanged;
    internal Action? QuickAction { get; set; }

    internal static void ConfirmAction()
    {
        if (!OperatingSystem.IsMacOS() || !Dispatcher.UIThread.CheckAccess())
        {
            return;
        }
        try
        {
            Feedback();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            // Optional when running with an older native bridge or a portable tray.
        }
    }

    [DllImport(Library, EntryPoint = "amp_feedback", ExactSpelling = true)]
    private static extern void Feedback();

    private MacStatusItem(Action<PixelRect> toggle, Action<bool> motionChanged)
    {
        // The native bridge sends the initial value on creation, then watches
        // for changes. Preserve the user's animation preference separately.
        _motion = reduced => Dispatcher.UIThread.Post(() =>
        {
            if (_handle != 0)
            {
                motionChanged(reduced != 0);
            }
        });
        // Let AppKit finish dispatching the click before showing or closing an Avalonia window.
        Func<PixelRect?> readBounds = GetBounds;
        _click = (x, y, width, height) => Dispatcher.UIThread.Post(() =>
        {
            if (_handle != 0)
            {
                toggle(ResolveClickAnchor(new PixelRect(x, y, width, height), readBounds));
            }
        });
        _quickClick = () =>
        {
            if (_handle == 0 || QuickAction is not { } action)
            {
                return 0;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (_handle != 0)
                {
                    action();
                }
            });
            return 1;
        };
        _hover = inside => Dispatcher.UIThread.Post(() =>
        {
            if (_handle != 0)
            {
                HoverChanged?.Invoke(inside != 0);
            }
        });
    }

    internal static MacStatusItem? TryCreate(Action<PixelRect> toggle, Action<bool> motionChanged)
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(10, 15) || !Dispatcher.UIThread.CheckAccess())
        {
            return null;
        }

        var item = new MacStatusItem(toggle, motionChanged);
        try
        {
            item._handle = Create(item._click, item._hover, item._motion, item._quickClick);
            return item._handle != 0 ? item : null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            AppLog.Write($"Native menu bar unavailable ({ex.GetType().Name}).");
            return null;
        }
    }

    internal void ShowFrame(TrayFrame frame, bool animate)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_handle == 0 || _shownFrame == frame)
        {
            return;
        }

        // Match the native Fold states and palette. Only confirmed display and lid
        // exemptions reach the artwork through TrayVisual.
        int options = (frame.Visual.Display ? 1 : 0) | (frame.Visual.Lid ? 2 : 0)
            | (frame.Visual.Partial ? 4 : 0) | (frame.Mains ? 8 : 0);
        // The hinge and symbol share one plane. A second whole-button fade
        // would leave a ghost of the open screen above the closed lid.
        bool transition = animate && _shownFrame is { } previous &&
            (previous.Theme != frame.Theme || previous.Compact != frame.Compact ||
             (!frame.Blend.HasValue && (previous.Visual.Mark != frame.Visual.Mark ||
              previous.Visual.Partial != frame.Visual.Partial)));
        ShowFold(_handle, State(frame.Visual.Mark), ThemeIndex(frame.Theme), options, frame.Level, frame.Compact ? 1 : 0,
            frame.Hover, frame.Scene, frame.LidPose, frame.LightPose, transition ? 1 : 0, frame.MainsPose,
            frame.Blend is { } blend ? State(blend.From) : 0, frame.Blend?.Step ?? -1);
        _shownFrame = frame;
    }

    private static int State(TrayMark mark) => mark switch
    {
        TrayMark.Unlimited => 0,
        TrayMark.Timed => 1,
        TrayMark.Process => 2,
        TrayMark.Paused => 3,
        TrayMark.Pending => 5,
        TrayMark.Failed => 6,
        TrayMark.Recovery => 7,
        _ => 4,
    };

    private static int ThemeIndex(string theme) => theme switch
    {
        "newyear" => 0,
        "dark" => 1,
        "light" => 2,
        "sunset" => 3,
        "forest" => 4,
        "glass" => 5,
        "aurora" => 6,
        "ocean" => 7,
        "sakura" => 8,
        "dunes" => 9,
        "cosmos" => 10,
        "city" => 11,
        "rain" => 12,
        "koi" => 13,
        "vinyl" => 14,
        "rail" => 15,
        "balloon" => 16,
        "ink" => 17,
        _ => 2,
    };

    /// <summary>Avalonia copies the current native pixels synchronously, including their original stride.</summary>
    internal Bitmap? Preview(string? swatchTheme)
    {
        Dispatcher.UIThread.VerifyAccess();
        var pixels = ReadPreview(_handle, swatchTheme is null ? -1 : ThemeIndex(swatchTheme), out var width, out var stride);
        return pixels == 0 ? null : new Bitmap(PixelFormat.Rgba8888, AlphaFormat.Premul, pixels,
            new PixelSize(width, 40), new Vector(96, 96), stride);
    }

    internal void ShowFeedback(string message, bool animate)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_handle != 0)
        {
            ShowShortcutFeedback(_handle, message, animate ? 1 : 0);
        }
    }

    internal void UpdateText(string tooltip, string timer, bool showTimer, bool animate)
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_handle == 0)
        {
            return;
        }

        if (_tooltip != tooltip || _timer != timer || showTimer != _showTimer)
        {
            SetText(_handle, _tooltip != tooltip ? tooltip : null, _timer != timer ? timer : null,
                showTimer ? 1 : 0, animate ? 1 : 0);
            _showTimer = showTimer;
            _tooltip = tooltip;
            _timer = timer;
        }
    }

    // AppKit can finish its first layout between the native action and the queued
    // callback. Keep valid coordinates from the clicked display. A missing result
    // still reaches the bounded, cancellable retry in App.ToggleFlyout.
    internal static PixelRect ResolveClickAnchor(PixelRect clicked, Func<PixelRect?> readBounds) =>
        clicked.Width == 0 ? readBounds() ?? clicked : clicked;

    /// <summary>Reads the current button bounds after AppKit has laid out the menu bar.</summary>
    internal PixelRect? GetBounds()
    {
        Dispatcher.UIThread.VerifyAccess();
        return _handle != 0 && ReadBounds(_handle, out var x, out var y, out var width, out var height) != 0
            ? new PixelRect(x, y, width, height)
            : null;
    }

    public void Dispose()
    {
        Dispatcher.UIThread.VerifyAccess();
        if (_handle != 0)
        {
            nint handle = _handle;
            _handle = 0;
            Destroy(handle);
            HoverChanged = null;
            QuickAction = null;
            GC.KeepAlive(_click);
            GC.KeepAlive(_quickClick);
            GC.KeepAlive(_hover);
            GC.KeepAlive(_motion);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ClickHandler(int x, int y, int width, int height);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int QuickClickHandler();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void HoverHandler(int inside);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void MotionHandler(int reduced);

    [DllImport(Library, EntryPoint = "amphetamine_status_item_preview_v2", ExactSpelling = true)]
    private static extern nint ReadPreview(nint handle, int theme, out int width, out int stride);

    // Require the matching frame protocol before registering a native button.
    [DllImport(Library, EntryPoint = "amphetamine_status_item_create_fold_v12", ExactSpelling = true)]
    private static extern nint Create(ClickHandler click, HoverHandler hover, MotionHandler motion, QuickClickHandler quickClick);

    [DllImport(Library, EntryPoint = "amphetamine_status_item_show_fold_v2", ExactSpelling = true)]
    private static extern void ShowFold(nint item, int state, int theme, int options,
        int level, int compact, int hover, int scene, int lidPose, int lightPose, int transition,
        int mainsPose, int fromState, int blendStep);

    [DllImport(Library, EntryPoint = "amphetamine_status_item_shortcut_feedback", ExactSpelling = true)]
    private static extern void ShowShortcutFeedback(nint item,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string message, int animate);

    [DllImport(Library, EntryPoint = "amphetamine_status_item_set_text", ExactSpelling = true)]
    private static extern void SetText(nint item,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? tooltip,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? timer, int showTimer, int animate);

    [DllImport(Library, EntryPoint = "amphetamine_status_item_get_bounds", ExactSpelling = true)]
    private static extern int ReadBounds(nint item, out int x, out int y, out int width, out int height);

    [DllImport(Library, EntryPoint = "amphetamine_status_item_destroy", ExactSpelling = true)]
    private static extern void Destroy(nint item);
}
