using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using AmphetamineNet.Native;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;

namespace AmphetamineNet;

public partial class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private MainViewModel? _main;
    private TrayMenu? _tray;
    private MacStatusItem? _statusItem;
    private TrayViewModel? _macTray;
    private TrayAnimator? _macAnimator;
    private IDisposable? _pendingTrayClick;
    private SessionPanel? _panel;
    private CustomDurationWindow? _custom;
    private readonly CancellationTokenSource _lifetime = new();
    private Task _startupNotice = Task.CompletedTask;
    private bool _exiting;
    private bool _readyToExit;

    /// <summary>Loads Avalonia XAML resources.</summary>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Creates services and the tray UI on startup.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            var settings = AppSettings.Load();
            Localization.SetLanguage(settings.Language);
            IKeepAwakeProvider? provider = CreateProvider();
            if (provider is null)
            {
                desktop.MainWindow = new Window
                {
                    Title = "AmphetamineNet", Width = 420, Height = 160,
                    Content = new TextBlock { Text = Localization.T("os.unsupported"), Margin = new Thickness(24) },
                };
            }
            else
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                desktop.ShutdownRequested += OnShutdownRequested;
                _main = new MainViewModel(provider, settings);
                DataContext = _main;
                _statusItem = OperatingSystem.IsMacOS() ? MacStatusItem.TryCreate(ToggleFlyout, OnStatusAppearance) : null;
                if (_statusItem is not null)
                {
                    // Finish initial styling and text layout before the first clickable image.
                    _macTray = new TrayViewModel(_main);
                    _macAnimator = new TrayAnimator(_main, frame => _statusItem.ShowFrame(frame, _main.MotionEnabled), native: true);
                    var panel = CreatePanel();
                    panel.PrepareFlyout();
                    _statusItem.HoverChanged += _macAnimator.SetHovered;
                    _main.MenuChanged += UpdateStatusItem;
                    _main.CountdownChanged += UpdateStatusItem;
                    UpdateStatusItem();
                }
                else
                {
                    var icon = new TrayIcon();
                    _tray = new TrayMenu(icon, _main, () => ShowPanel(), PromptCustomDuration, ExitApplication,
                        () => ShowPanel(compact: true), () => ShowPanel(appearance: true), OnTrayActivated);
                    TrayIcon.SetIcons(this, [icon]);
                    icon.IsVisible = true;
                }

                // GNOME may have no StatusNotifier host. Never strand a process with no way to stop it.
                if (OperatingSystem.IsLinux())
                {
                    desktop.MainWindow = CreatePanel();
                }

                UiDispatch.Post(() =>
                {
                    if (!_exiting)
                    {
                        if (OperatingSystem.IsMacOS())
                        {
                            var message = Localization.T("notify.body");
                            _startupNotice = Task.Run(() => ShowStartupNoticeAsync(message, _lifetime.Token));
                        }
                        _ = _main.StartConfiguredSessionAsync();
                    }
                });
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private IKeepAwakeProvider? CreateProvider()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new MacKeepAwakeService
            {
                PrepareForAdminPrompt = () => UiDispatch.Invoke(MacAppActivation.ActivateForAdminPrompt),
                FinishAdminPrompt = () => UiDispatch.Post(() =>
                {
                    if (_statusItem is not null)
                    {
                        MacAppActivation.ReturnToAccessory();
                    }
                    else
                    {
                        ReturnToMenuBar();
                    }
                }),
            };
        }
        if (OperatingSystem.IsWindows())
        {
            return new WindowsKeepAwakeProvider();
        }
        if (OperatingSystem.IsLinux())
        {
            return new LinuxKeepAwakeProvider();
        }
        return null;
    }

    /// <summary>Keep the existing menu-bar discovery hint off the UI thread, bounded by app lifetime.</summary>
    private static async Task ShowStartupNoticeAsync(string message, CancellationToken lifetime)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        // A launch hint is no longer useful once the first few seconds have passed.
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo("/usr/bin/osascript")
            {
                UseShellExecute = false,
                ArgumentList =
                {
                    "-e", "on run argv",
                    "-e", "display notification (item 1 of argv) with title \"AmphetamineNet\"",
                    "-e", "end run", message,
                },
            },
        };
        try
        {
            if (!deadline.IsCancellationRequested && process.Start())
            {
                try
                {
                    await process.WaitForExitAsync(deadline.Token);
                }
                catch (OperationCanceledException) when (deadline.IsCancellationRequested)
                {
                    process.Kill();
                }
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            AppLog.Write($"Startup notification unavailable ({ex.GetType().Name}).");
        }
    }

    private void OnStatusAppearance(bool reducedMotion)
    {
        _main?.SetReducedMotion(reducedMotion);
        _panel?.InvalidateNativePreview();
    }

    private void UpdateStatusItem()
    {
        if (_main is not null && _macTray is not null)
        {
            _statusItem?.UpdateText(_macTray.TrayToolTip, _main.TrayTimer, _main.ShowTrayTimer, _main.MotionEnabled);
        }
    }

    private void OnTrayActivated()
    {
        if (TrayAnchor.AtPointer() is { } anchor)
        {
            ToggleFlyout(anchor);
        }
        else
        {
            ShowPanel();
        }
    }

    private void ToggleFlyout(PixelRect anchor)
    {
        if (_exiting || _main is null)
        {
            return;
        }
        if (_pendingTrayClick is not null)
        {
            // A second click while AppKit is laying out the first button cancels the first.
            _pendingTrayClick.Dispose();
            _pendingTrayClick = null;
            return;
        }
        if (_custom is not null)
        {
            _custom.Activate();
            return;
        }
        if (_panel is { IsFlyout: true, IsVisible: true, IsPinned: false } open)
        {
            open.DismissFlyout();
            return;
        }

        if (_statusItem is { } item && anchor.Width == 0)
        {
            // AppKit may dispatch the action before it has moved the status window to the menu bar.
            _pendingTrayClick = AwaitTrayButton(item.GetBounds, bounds =>
            {
                _pendingTrayClick = null;
                if (bounds.HasValue)
                {
                    ToggleFlyout(bounds.Value);
                }
                else
                {
                    ShowPanel();
                }
            });
            return;
        }

        var panel = _panel ?? CreatePanel();
        panel.AttachToTray(anchor, _statusItem is not null);
        if (_statusItem is not null)
        {
            panel.FollowTrayLayout(_statusItem.GetBounds);
        }
    }

    internal static IDisposable AwaitTrayButton(Func<PixelRect?> read, Action<PixelRect?> complete)
    {
        var started = Stopwatch.GetTimestamp();
        return Avalonia.Threading.DispatcherTimer.Run(() =>
        {
            var bounds = read();
            // Bound the retry to startup. If no host appears, use the regular window.
            if (bounds is null && Stopwatch.GetElapsedTime(started).TotalSeconds < 1)
            {
                return true;
            }
            complete(bounds);
            return false;
        }, TimeSpan.FromMilliseconds(16));
    }

    private SessionPanel CreatePanel()
    {
        var panel = new SessionPanel(_main!, PromptCustomDuration, ExitApplication)
        {
            ReuseFlyout = _statusItem is not null,
            TrayAnimation = _macAnimator ?? _tray?.Animator,
        };
        _panel = panel;
        if (_statusItem is not null)
        {
            panel.UseNativePreview(_statusItem.Preview);
        }
        panel.Closing += (_, e) =>
        {
            if (OperatingSystem.IsLinux() && !_readyToExit && !panel.IsFlyout)
            {
                e.Cancel = true;
                UiDispatch.Post(ExitApplication);
            }
        };
        panel.Closed += (_, _) =>
        {
            _panel = null;
            ReturnToMenuBar();
        };
        return panel;
    }

    private void ShowPanel(bool compact = false, bool appearance = false)
    {
        if (_exiting || _main is null)
        {
            return;
        }
        if (_custom is not null)
        {
            _custom.Activate();
            return;
        }

        if (_statusItem is null)
        {
            MacAppActivation.ActivateForAdminPrompt();
        }
        else if (_statusItem.GetBounds() is { } anchor)
        {
            // A failed shutdown can require recovery before the first tray click.
            (_panel ?? CreatePanel()).AttachToTray(anchor, menuBarTimer: true);
            return;
        }
        else if (_panel is { IsFlyout: true, IsVisible: false })
        {
            // If AppKit cannot locate the button, open a normal, decorated window instead.
            _panel.Close();
        }
        var panel = _panel ?? CreatePanel();
        panel.SetCompact(compact);
        if (!panel.IsVisible)
        {
            panel.Show();
        }
        if (panel.WindowState == WindowState.Minimized)
        {
            panel.WindowState = WindowState.Normal;
        }
        panel.Activate();
        if (appearance)
        {
            panel.ShowAppearance(true);
        }
    }

    private void ReturnToMenuBar()
    {
        if (_statusItem is null && _panel is null && _custom is null)
        {
            MacAppActivation.ReturnToAccessory();
        }
    }

    private async void PromptCustomDuration()
    {
        if (_exiting || _main is null || _main.IsBusy || _main.NeedsRecovery)
        {
            return;
        }
        if (_custom is not null)
        {
            _custom.Activate();
            return;
        }

        MacAppActivation.ActivateForAdminPrompt();
        try
        {
            var dialog = new CustomDurationWindow(_main.CustomDurationMinutes);
            PanelTheme.Apply(dialog, _main.Theme, _main.MotionEnabled);
            _custom = dialog;
            if (_panel is { IsVisible: true } owner)
            {
                await dialog.ShowDialog(owner);
            }
            else
            {
                var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                dialog.Closed += (_, _) => closed.TrySetResult();
                dialog.Show();
                await closed.Task;
            }
            _custom = null;
            ReturnToMenuBar();
            if (!_exiting && dialog.ResultMinutes is { } minutes)
            {
                await _main.SetCustomDurationAndStartAsync(minutes);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"Timer dialog failed ({ex.GetType().Name}).");
        }
        finally
        {
            if (_custom is { IsVisible: false })
            {
                _custom = null;
                ReturnToMenuBar();
            }
        }
    }

    private void OnShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    {
        if (!_readyToExit)
        {
            e.Cancel = true;
            UiDispatch.Post(ExitApplication);
        }
    }

    /// <summary>Wait for in-flight cancellation and verified release before dismissing the last UI.</summary>
    public async void ExitApplication()
    {
        if (_exiting || _main is null || _desktop is null)
        {
            return;
        }
        _exiting = true;
        _pendingTrayClick?.Dispose();
        _pendingTrayClick = null;
        _custom?.Close();
        await _lifetime.CancelAsync();
        if (!await _main.CloseAsync())
        {
            _exiting = false;
            ShowPanel();
            return;
        }

        await _startupNotice;
        _lifetime.Dispose();
        _readyToExit = true;
        _desktop.ShutdownRequested -= OnShutdownRequested;
        // A premeasured window may never have been shown or registered with the desktop lifetime.
        if (_panel is { ReuseFlyout: true })
        {
            _panel.Close();
        }
        _main.MenuChanged -= UpdateStatusItem;
        _main.CountdownChanged -= UpdateStatusItem;
        if (_macAnimator is not null)
        {
            _statusItem!.HoverChanged -= _macAnimator.SetHovered;
            _macAnimator.Dispose();
        }
        _statusItem?.Dispose();
        _statusItem = null;
        _tray?.Dispose();
        TrayIcon.SetIcons(this, null);
        _main.Dispose();
        _desktop.Shutdown();
    }
}
