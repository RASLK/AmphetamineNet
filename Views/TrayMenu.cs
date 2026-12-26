using Avalonia.Controls;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet.Views;

/// <summary>Keep native menu instances stable across countdown ticks and tray image changes.</summary>
internal sealed class TrayMenu : IDisposable
{
    private readonly TrayViewModel _tray;
    private readonly MainViewModel _main;
    private readonly TrayIcon _icon;
    private readonly NativeMenuItem _status = new() { IsEnabled = false };
    private readonly NativeMenuItem _detail = new() { IsEnabled = false };
    private readonly NativeMenuItem _notice = new() { IsEnabled = false };
    private readonly NativeMenuItem _toggle = new();
    private readonly NativeMenuItem _extend = new();
    private readonly NativeMenuItem _retry = new();
    private readonly NativeMenuItem _cancel = new();
    private readonly NativeMenuItem _panel = new();
    private readonly NativeMenuItem _mini = new();
    private readonly NativeMenuItem _timer = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem _custom = new();
    private readonly NativeMenuItem _ownDuration = new() { ToggleType = MenuItemToggleType.Radio };
    private readonly NativeMenuItem _display = new() { ToggleType = MenuItemToggleType.CheckBox };
    private readonly NativeMenuItem _lid = new() { ToggleType = MenuItemToggleType.CheckBox };
    private readonly NativeMenuItem _language = new() { Menu = new NativeMenu() };
    private readonly NativeMenuItem _appearance = new();
    private readonly NativeMenuItem _exit = new();
    private readonly Dictionary<int, NativeMenuItem> _durations = new();
    private readonly Dictionary<int, NativeMenuItem> _quick = new();
    private readonly Dictionary<string, NativeMenuItem> _languages = new();
    private readonly Action _open;
    internal TrayAnimator Animator { get; }
    private readonly WindowIcon?[] _frames = new WindowIcon[TrayFrame.Peak + 1];
    private TrayFrame? _baseFrame;

    internal TrayMenu(TrayIcon icon, MainViewModel main, Action open, Action custom, Action exit,
        Action? openCompact = null, Action? openAppearance = null, Action? toggleFlyout = null)
    {
        _main = main;
        _tray = new TrayViewModel(main);
        _icon = icon;
        _open = toggleFlyout ?? open;
        var menu = new NativeMenu();
        menu.Items.Add(_status);
        menu.Items.Add(_detail);
        menu.Items.Add(_notice);
        menu.Items.Add(new NativeMenuItemSeparator());
        _panel.Click += (_, _) => open();
        menu.Items.Add(_panel);
        if (openCompact is not null)
        {
            _mini.Click += (_, _) => openCompact();
            menu.Items.Add(_mini);
        }

        _toggle.Command = main.ToggleSessionCommand;
        _extend.Command = main.ExtendSessionCommand;
        _cancel.Command = main.CancelCommand;
        _retry.Command = main.RetryCommand;
        menu.Items.Add(_toggle);
        menu.Items.Add(_extend);
        menu.Items.Add(_cancel);
        menu.Items.Add(_retry);
        menu.Items.Add(new NativeMenuItemSeparator());
        foreach (var minutes in new[] { 15, 30, 60 })
        {
            var item = Duration(minutes, false);
            _quick.Add(minutes, item);
            menu.Items.Add(item);
        }

        foreach (var minutes in MainViewModel.PresetDurations)
        {
            var item = Duration(minutes, true);
            _durations.Add(minutes, item);
            _timer.Menu!.Items.Add(item);
        }
        _ownDuration.Command = main.StartWithDurationCommand;
        _timer.Menu!.Items.Add(_ownDuration);
        _timer.Menu.Items.Add(new NativeMenuItemSeparator());
        _custom.Click += (_, _) => custom();
        _timer.Menu.Items.Add(_custom);
        menu.Items.Add(_timer);

        _display.Click += (_, _) => _main.ToggleOption(display: true);
        _lid.Click += (_, _) => _main.ToggleOption(display: false);
        menu.Items.Add(_display);
        if (main.SupportsClosedLid)
        {
            menu.Items.Add(_lid);
        }

        menu.Items.Add(new NativeMenuItemSeparator());
        foreach (var language in Localization.Languages)
        {
            var item = new NativeMenuItem(language.NativeName) { ToggleType = MenuItemToggleType.Radio };
            item.Click += (_, _) => main.Language = language.Code;
            _language.Menu!.Items.Add(item);
            _languages.Add(language.Code, item);
        }
        if (openAppearance is not null)
        {
            _appearance.Click += (_, _) => openAppearance();
            menu.Items.Add(_appearance);
        }
        menu.Items.Add(_language);
        _exit.Click += (_, _) => exit();
        menu.Items.Add(_exit);
        if (OperatingSystem.IsMacOS())
        {
            // Avalonia 12.1.0 forwards changes only. Explicitly initialize the native
            // template flag before the first image so the host preserves the artwork.
            MacOSProperties.SetIsTemplateIcon(icon, true);
            MacOSProperties.SetIsTemplateIcon(icon, false);
        }
        Animator = new TrayAnimator(main, ShowFrame, native: false);
        Refresh();
        _icon.Menu = menu;
        _icon.Clicked += OnIconClicked;
        main.MenuChanged += Refresh;
        // Avalonia 12.1.0 resets D-Bus menu IDs on every item change. On Linux
        // keep a stable deadline in the menu and the live countdown in the panel.
        if (!OperatingSystem.IsLinux())
        {
            main.CountdownChanged += RefreshTime;
        }
    }

    private NativeMenuItem Duration(int minutes, bool selectable) => new()
    {
        ToggleType = selectable ? MenuItemToggleType.Radio : MenuItemToggleType.None,
        CommandParameter = minutes,
        Command = _main.StartWithDurationCommand,
    };

    private void OnIconClicked(object? sender, EventArgs e) => _open();

    private void RefreshTime()
    {
        // A shorter display timer and the user's own timer can both change under an indefinite job.
        if (_main.HasAgentJobs)
        {
            RefreshDetails();
        }
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        var header = _tray.SessionHeader;
        _status.Header = header;
        _icon.ToolTipText = TrayViewModel.FormatToolTip(header, _detail.Header, _notice.Header);
    }

    private void RefreshDetails()
    {
        _detail.Header = _tray.Detail ?? "";
        _detail.IsVisible = !string.IsNullOrEmpty(_detail.Header);
        var notice = _tray.Notice;
        _notice.Header = notice ?? "";
        _notice.IsVisible = !string.IsNullOrEmpty(notice);
    }

    private void Refresh()
    {
        RefreshDetails();
        RefreshStatus();
        _toggle.Header = _tray.ToggleSessionHeader;
        _toggle.IsVisible = !_main.IsBusy && !_main.NeedsRecovery;
        _panel.Header = Localization.T("menu.panel");
        _mini.Header = Localization.T("panel.compact");
        _mini.IsVisible = _main.IsSessionActive && !_main.IsBusy && !_main.IsPartial;
        _extend.Header = Localization.T("panel.extend");
        _extend.IsVisible = _main.CanExtend;
        _cancel.Header = _main.CancelText;
        _cancel.IsVisible = _main.CanCancel;
        _retry.Header = Localization.T(_main.NeedsRecovery ? "panel.recover" : "panel.retry");
        _retry.IsVisible = _main.CanRetry;

        _timer.Header = Localization.T(_main.IsSessionActive ? "menu.restart" : "menu.timer");
        _timer.IsEnabled = !_main.IsBusy && !_main.NeedsRecovery && !_main.IsPaused;
        _custom.Header = Localization.T("menu.custom_time");
        foreach (var (minutes, item) in _quick)
        {
            item.Header = Localization.FormatDuration(minutes);
            item.IsVisible = _main.CanStart && minutes != _main.SelectedDurationMinutes;
        }
        foreach (var (minutes, item) in _durations)
        {
            item.Header = Localization.FormatDuration(minutes);
            item.IsChecked = minutes == _main.SelectedDurationMinutes;
        }

        var custom = _main.CustomDurationMinutes;
        _ownDuration.IsVisible = custom.HasValue && !_durations.ContainsKey(custom.Value);
        if (_ownDuration.IsVisible)
        {
            _ownDuration.Header = Localization.FormatDuration(custom!.Value);
            _ownDuration.CommandParameter = custom.Value;
            _ownDuration.IsChecked = custom.Value == _main.SelectedDurationMinutes;
        }
        _display.Header = Localization.T("mod.display");
        _lid.Header = Localization.T("mod.closed_lid");
        _display.IsVisible = _lid.IsVisible = !_main.NeedsRecovery && !_main.IsPaused && (!_main.IsBusy || _main.IsSessionActive);
        _display.IsChecked = _main.DisplayChecked;
        _lid.IsChecked = _main.LidChecked;
        _display.IsEnabled = _lid.IsEnabled = !_main.IsBusy && !_main.NeedsRecovery;
        _language.Header = Localization.T("menu.language");
        _appearance.Header = Localization.T("theme.title") + "…";
        _appearance.IsEnabled = !_main.IsBusy;
        foreach (var (code, item) in _languages)
        {
            item.IsChecked = code == _main.Language;
        }
        _exit.Header = Localization.T("menu.quit");
    }

    private void ShowFrame(TrayFrame frame)
    {
        var basis = frame with { Glow = 0 };
        if (_baseFrame != basis)
        {
            Array.Clear(_frames);
            _baseFrame = basis;
        }
        ref var icon = ref _frames[frame.Glow];
        if (icon is null)
        {
            using var png = TrayIconPainter.Render(frame);
            icon = new WindowIcon(png);
        }
        _icon.Icon = icon;
    }

    public void Dispose()
    {
        Animator.Dispose();
        Array.Clear(_frames);
        _main.MenuChanged -= Refresh;
        _main.CountdownChanged -= RefreshTime;
        _icon.Clicked -= OnIconClicked;
        _icon.IsVisible = false;
        _icon.Dispose();
    }
}
