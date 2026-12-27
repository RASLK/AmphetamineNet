using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet.Views;

/// <summary>
/// Shows the current keep-awake session and its controls.
/// </summary>
internal sealed partial class SessionPanel : Window
{
    private readonly MainViewModel _main;
    private const int TransientPreview = TrayFrame.SceneFrames * 2;
    private readonly Bitmap?[] _previewImages = new Bitmap?[Math.Max(
        (TrayFrame.Lift + 1) * (TrayFrame.Peak + 1), TransientPreview + 1)];
    private TrayFrame? _previewBasis;
    private Func<string?, Bitmap?>? _readNativePreview;
    private string? _language;
    private bool _compact;
    internal TrayAnimator? TrayAnimation { get; set; }
    internal bool ReuseFlyout { get; init; }

    /// <summary>
    /// Creates a panel for the application's session model.
    /// </summary>
    /// <param name="main">Session model shared with the tray.</param>
    /// <param name="promptCustomDuration">Opens the custom duration dialog.</param>
    /// <param name="exit">Quits the application.</param>
    public SessionPanel(MainViewModel main, Action promptCustomDuration, Action exit)
    {
        _main = main;
        InitializeComponent();
        DataContext = main;
        InitializeOptionArt();
        InitializeAppearance();
        InitializeModes();
        InitializeConfirmation();

        ConfigurePreset(Start15, 15);
        ConfigurePreset(Start30, 30);
        ConfigurePreset(Start60, 60);
        ConfigurePreset(Start5, 5);
        ConfigurePreset(Start120, 120);
        ConfigurePreset(Start300, 300);
        ConfigurePreset(Start480, 480);
        ConfigurePreset(StartIndefinite, 0);
        More.Click += (_, _) => ShowMore(!MoreDurations.IsVisible);
        Compact.Click += (_, _) => SetCompact(true);
        Expand.Click += (_, _) => SetCompact(false);
        StopSession.Command = main.StopSessionCommand;
        ExtendSession.Command = main.ExtendSessionCommand;
        RetrySession.Command = main.RetryCommand;
        KeepApplied.Command = main.KeepAppliedCommand;
        CancelSession.Command = main.CancelCommand;
        CustomDuration.Click += (_, _) =>
        {
            if (CanChooseDuration)
            {
                if (IsFlyout || _restart)
                {
                    SelectMode(StartMode.Custom);
                }
                else
                {
                    promptCustomDuration();
                }
            }
        };
        ExitApplication.Click += (_, _) => exit();

        DisplayLabel.Target = DisplaySwitch;
        LidLabel.Target = LidSwitch;
        EnableRowTap(DisplayRow, DisplaySwitch);
        EnableRowTap(LidRow, LidSwitch);
        EnableRowTap(PowerRow, PowerSwitch);
        EnableRowTap(MotionRow, MotionSwitch);
        EnableRowTap(TrayTimerRow, TrayTimerSwitch);
        // Dragging a ToggleSwitch changes IsChecked without raising Click.
        // A refresh from the model already agrees with the confirmed state.
        DisplaySwitch.IsCheckedChanged += (_, _) =>
        {
            if (!main.IsBusy && DisplaySwitch.IsChecked != main.DisplayChecked)
            {
                ExpectConfirmation(DisplaySwitch);
                main.ToggleOption(display: true);
            }
        };
        LidSwitch.IsCheckedChanged += (_, _) =>
        {
            if (!main.IsBusy && LidSwitch.IsChecked != main.LidChecked)
            {
                ExpectConfirmation(LidSwitch);
                main.ToggleOption(display: false);
            }
        };
        LidRow.IsVisible = main.SupportsClosedLid;

        LanguagePicker.ItemsSource = Localization.Languages;
        LanguagePicker.DisplayMemberBinding = new Binding(nameof(Localization.LanguageInfo.NativeName));
        RefreshLanguage();
        LanguagePicker.SelectionChanged += (_, _) =>
        {
            if (LanguagePicker.SelectedItem is Localization.LanguageInfo language && language.Code != main.Language)
            {
                main.Language = language.Code;
            }
        };

        SetupPreferences();
        AddHandler(KeyDownEvent, OnPanelKeyDown, RoutingStrategies.Tunnel);
    }

    internal static void EnableRowTap(Grid row, ToggleSwitch toggle)
    {
        row.Tapped += (_, e) =>
        {
            // The switch handles its own click and drag. Leave it as the single keyboard target.
            if (toggle.IsEffectivelyEnabled && e.Source is Visual source &&
                source != toggle && !toggle.IsVisualAncestorOf(source))
            {
                toggle.IsChecked = toggle.IsChecked != true;
                e.Handled = true;
            }
        };
        toggle.IsCheckedChanged += (_, _) => row.Classes.Set("on", toggle.IsChecked == true);
    }

    protected override void OnOpened(EventArgs e)
    {
        AttachShortcutFeedback();
        if (_main.Agents is { } agents)
        {
            agents.TimeChanged += RefreshAgentCountdown;
        }
        _main.MenuChanged += RefreshState;
        _main.TimingEdited += OnTimingEdited;
        _main.CountdownChanged += RefreshCountdown;
        _main.AppearanceChanged += ApplyAppearance;
        PropertyChanged += OnWindowChanged;
        if (Application.Current is { } app)
        {
            app.ActualThemeVariantChanged += OnSystemThemeChanged;
        }
        if (TrayAnimation is not null && WindowState != WindowState.Minimized)
        {
            TrayAnimation.FrameChanged += ShowTrayFrame;
            RefreshPreview();
        }
        Localization.LanguageChanged += OnLanguageChanged;
        if (!IsFlyout)
        {
            RefreshLanguage();
        }
        if (Preferences is { Recovery: not MacSleepRecoveryStatus.None })
        {
            OpenPreferences();
        }
        // Show resolves pending template and session changes. The platform may
        // have accepted that resize while the root still has its initial bounds.
        if (IsFlyout && FlyoutRoot.Bounds.Size != ClientSize)
        {
            Arrange(new Rect(ClientSize));
        }
        base.OnOpened(e);
        StartTransition(IsFlyout && _screenScale > 0 ? Header : Contents);
    }

    private void DetachPanel()
    {
        DetachShortcutFeedback();
        if (_main.Agents is { } agents)
        {
            agents.TimeChanged -= RefreshAgentCountdown;
        }
        ClosePreferences();
        _main.MenuChanged -= RefreshState;
        _main.TimingEdited -= OnTimingEdited;
        CancelConfirmation();
        _main.CountdownChanged -= RefreshCountdown;
        _main.AppearanceChanged -= ApplyAppearance;
        CancelGalleryPreview();
        PropertyChanged -= OnWindowChanged;
        if (Application.Current is { } app)
        {
            app.ActualThemeVariantChanged -= OnSystemThemeChanged;
        }
        if (TrayAnimation is not null)
        {
            TrayAnimation.FrameChanged -= ShowTrayFrame;
        }
        EndMotion();
        CancelDismiss();
        _pendingPlacement?.Dispose();
        _pendingPlacement = null;
        ResetMode();
        Localization.LanguageChanged -= OnLanguageChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        DetachPanel();
        ClearPreview();
        ClearSwatches();
        base.OnClosed(e);
    }

    private void ConfigurePreset(Button button, int minutes)
    {
        button.CommandParameter = minutes;
        button.Command = _main.StartWithDurationCommand;
        if (minutes > 0)
        {
            button.Content = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        }
    }

    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (HandlePreferencesKey(e))
        {
            return;
        }
        if (e.Key != Key.Escape || LanguagePicker.IsDropDownOpen)
        {
            return;
        }
        if (_main.CanCancel)
        {
            e.Handled = true;
            _main.CancelCommand.Execute(null);
        }
        else if (AppearancePage.IsVisible)
        {
            ShowAppearance(false);
            e.Handled = true;
        }
        else if (AgentHost is { IsVisible: true, Content: AgentJobsPanel { Expanded: true } jobs })
        {
            jobs.Collapse();
            e.Handled = true;
        }
        else if (_compact)
        {
            e.Handled = true;
            SetCompact(false);
        }
        else if (_restart && !MoreDurations.IsEffectivelyVisible)
        {
            e.Handled = true;
            ToggleRestart();
            RestartTimer.Focus(NavigationMethod.Tab);
        }
        else if (_mode != StartMode.Duration)
        {
            if (ProfileHost.Content is not ProfilePicker picker || !picker.CancelEdit())
            {
                SelectMode(StartMode.Duration);
                DurationMode.Focus();
            }
            e.Handled = true;
        }
        else if (MoreDurations.IsEffectivelyVisible)
        {
            e.Handled = true;
            ShowMore(false);
            More.Focus();
        }
        else if (IsFlyout)
        {
            e.Handled = true;
            DismissFlyout();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshShortcutFeedback();
        RefreshLanguage();
        StartTransition(PanelBody);
    }

    private void RefreshLanguage()
    {
        RefreshPreferencesLanguage();
        _language = Localization.CurrentLanguage;
        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        foreach (var button in new[] { Start15, Start30, Start60, StartIndefinite, Start5, Start120, Start300, Start480 })
        {
            var label = Localization.FormatDuration((int)button.CommandParameter!);
            if (button.Content is TextBlock text)
            {
                text.Text = label;
            }

            AutomationProperties.SetName(button, label);
            ToolTip.SetTip(button, label);
        }

        CustomDurationText.Text = Localization.T("menu.custom_time");
        KeepAppliedText.Text = Localization.T("panel.accept");
        TranslateAppearance();
        TranslateModes();
        CompactText.Text = Localization.T("panel.compact");
        AutomationProperties.SetName(Compact, CompactText.Text);
        ToolTip.SetTip(Compact, CompactText.Text);
        AutomationProperties.SetName(Expand, Localization.T("panel.expand"));
        ToolTip.SetTip(Expand, Localization.T("panel.expand") + " (Esc)");
        ShowMore(MoreDurations.IsVisible);
        UndoMessage.Text = Localization.T("mode.changed");
        UndoTime.Content = Localization.T("mode.undo");
        AutomationProperties.SetHelpText(UndoTime, Localization.T("mode.undo_hint"));
        DisplayText.Text = Localization.T("mod.display");
        LidText.Text = Localization.T("mod.closed_lid");
        AutomationProperties.SetLabeledBy(DisplaySwitch, DisplayText);
        AutomationProperties.SetLabeledBy(LidSwitch, LidText);
        AutomationProperties.SetName(DisplaySwitch, DisplayText.Text);
        AutomationProperties.SetName(LidSwitch, LidText.Text);
        ExtendText.Text = Localization.T("panel.extend");
        StopText.Text = Localization.T("menu.stop");
        ExitText.Text = Localization.T("menu.quit");
        AutomationProperties.SetName(LanguagePicker, Localization.T("menu.language"));
        ToolTip.SetTip(LanguagePicker, Localization.T("menu.language"));
        LanguagePicker.SelectedItem = Localization.Languages.First(l => l.Code == Localization.CurrentLanguage);

        RefreshState();
    }

    private void ShowMore(bool more)
    {
        if (MoreDurations.IsVisible != more)
        {
            StartTransition(QuickActions);
        }
        MoreDurations.IsVisible = more;
        MoreText.Text = Localization.T(more ? "panel.less" : "panel.more");
        Chevron.RenderTransform = new RotateTransform(more ? 180 : 0);
        AutomationProperties.SetName(More, MoreText.Text);
    }

    /// <summary>Pin only by explicit request. An end or lost option always restores the full controls.</summary>
    internal void SetCompact(bool compact)
    {
        if (compact != _compact)
        {
            StartTransition(Contents);
        }
        if (!_main.StartupBlocked)
        {
            ClosePreferences();
        }
        AppearancePage.IsVisible = false;
        _compact = compact && _main.IsSessionActive && !_main.IsPartial && !_main.IsBusy;
        RefreshState();
    }

    private void RefreshLayout()
    {
        var shared = _main.HasAgentJobs;
        var canPin = _main.IsSessionActive && !_main.IsPartial && !_main.IsBusy;
        var appearance = AppearancePage.IsVisible || PreferencesHost.IsVisible;
        // A successful tray toggle goes through Updating. Retain the requested
        // layout while waiting, but let any system authorization sheet come first.
        _compact &= _main.IsSessionActive && !_main.IsPartial;
        RefreshAgentJobs(appearance);
        var reviewingJobs = AgentHost is { IsVisible: true, Content: AgentJobsPanel { Expanded: true } };
        Compact.IsVisible = canPin && !_compact && !appearance && !reviewingJobs && !_restart;
        SessionTools.IsVisible = Compact.IsVisible;
        Expand.IsVisible = _compact;
        Topmost = (_compact || IsFlyout) && !_main.IsBusy;
        Width = Math.Min(MaxWidth, (_compact ? 320 : 408) + (IsFlyout ? 2 * FrameInset : 0));
        // Shared sessions need a disclosure row and an owner label. Reserve that space
        // in the illustration and gaps, keeping the hit targets at least 44 DIP high.
        var dense = (shared || _restart) && !appearance && !_compact;
        // On short displays allow for wrapping with taller fallback fonts.
        // Reclaim space from artwork and gaps, keeping the controls intact.
        var shortFlyout = IsFlyout && MaxHeight - 2 * FrameInset < 630 && !appearance && !_compact;
        HeaderArt.Height = appearance ? 108 : (dense ? 126 : 148) - (shortFlyout ? 14 : 0);
        HeaderArt.IsVisible = !_compact;
        Header.MinHeight = _compact ? 0 : HeaderArt.Height;
        // A confirmed power option can make the deadline summary wrap to a second line.
        var reserveDeadlineDetail = !_compact && !appearance && !shared && _main.IsTimedSession;
        SessionDetail.MinHeight = reserveDeadlineDetail ? 32 : 0;
        HeaderText.Margin = _compact ? new Thickness(16, 11, 54, 11)
            : appearance ? new Thickness(22, 9, 108, 14)
            : dense && shortFlyout ? new Thickness(22, 4, 112, 6)
            : dense ? new Thickness(22, 6, 112, 16)
            : reserveDeadlineDetail ? new Thickness(22, 7, 116, 15)
            : new Thickness(22, 14, 115, 20);
        LanguagePicker.IsVisible = Preferences is null;
        PreferencesButton.IsVisible = Preferences is not null;
        FooterActions.ColumnDefinitions[2].Width = Preferences is null ? GridLength.Auto : GridLength.Star;
        Footer.IsVisible = !_compact && !appearance && _mode != StartMode.Profiles;
        PanelBody.Spacing = _compact ? 3 : shortFlyout ? 4 : dense || _mode == StartMode.Process ? 5 : IsFlyout ? 8 : 12;
        // The lower edge remains clear when profiles or preferences scroll over the artwork.
        Surface.Margin = !Footer.IsVisible && !_compact ? new Thickness(0, 0, 0, 9) : default;
        PanelBody.Margin = _compact ? new Thickness(12, 10) :
            new Thickness(20, shortFlyout ? 5 : dense ? 9 : 16, 20, Footer.IsVisible ? PanelBody.Spacing : 6);
        Options.Spacing = _mode == StartMode.Process ? 0 : shortFlyout ? 1 : dense ? 2 : 5;
        PersonalTitle.IsVisible = shared && !appearance && (_main.HasSession || !_compact && _main.CanStart);
        PersonalTitle.Text = PersonalTitle.IsVisible ? _main.PersonalTitle : null;
        UpdateSky();
        Options.IsVisible = !reviewingJobs && !_compact && !appearance && !_main.NeedsRecovery &&
            (!_main.IsPaused || _main.CanEditSessionPower) && _mode != StartMode.Profiles &&
            (!_main.IsBusy || _main.IsSessionActive);
        if (!Options.IsVisible)
        {
            ResetOptions();
        }
        RefreshRecentDuration();
    }

    private void RefreshRecentDuration()
    {
        if (_main.CustomDurationMinutes is { } recent && !MainViewModel.PresetDurations.Contains(recent))
        {
            if (!Equals(StartRecent.CommandParameter, recent))
            {
                ConfigurePreset(StartRecent, recent);
            }
            StartRecent.IsVisible = true;
            var label = Localization.FormatDuration(recent);
            ((TextBlock)StartRecent.Content!).Text = label;
            AutomationProperties.SetName(StartRecent, label);
        }
        else
        {
            StartRecent.IsVisible = false;
        }
    }

    private void RefreshState()
    {
        RefreshSessionEditor();
        ModeGrid.ColumnDefinitions[2].Width = ModeGrid.ColumnDefinitions[3].Width =
            _restart ? new GridLength(0) : GridLength.Star;
        if (_main.IsBusy || (_main.CanRetry && _lastState?.Partial != _main.IsPartial))
        {
            AppearancePage.IsVisible = false;
        }
        AnimateSessionChange();
        RefreshLayout();
        var error = _main.NeedsRecovery || (_main.CanRetry && !_main.IsSessionActive);
        RefreshHeader(error);
        RefreshOptions();
        RefreshActions();
        RefreshConfirmation();
        RefreshProgress();
    }

    private void RefreshPreview()
    {
        ShowTrayFrame(TrayAnimation?.Current ?? TrayAnimator.Snapshot(_main));
    }

    internal void UseNativePreview(Func<string?, Bitmap?> read)
    {
        _readNativePreview = read;
        ClearPreview();
        ClearSwatches();
        RefreshPreview();
    }

    // The menu bar can change its contrast or material independently of the
    // selected theme. Cached frames must also expire while this window is hidden.
    internal void InvalidateNativePreview()
    {
        if (_readNativePreview is not null)
        {
            ClearPreview();
            ClearSwatches();
            if (IsVisible)
            {
                RefreshPreview();
            }
        }
    }

    /// <summary>Reuse the frame already chosen by the tray, including hover. A hidden panel
    /// never receives animation ticks. Keep just one state, theme and fill level in memory.</summary>
    private void ShowTrayFrame(TrayFrame frame)
    {
        if (WindowState == WindowState.Minimized)
        {
            return;
        }
        var hasScene = _readNativePreview is not null && frame.Scene >= 0;
        var basis = frame with { Glow = 0, Hover = 0, Scene = hasScene ? 0 : -1,
            LidPose = -1, LightPose = -1, MainsPose = -1, Blend = null };
        if (basis != _previewBasis)
        {
            ClearPreview();
            _previewBasis = basis;
            RefreshSwatches();
        }
        // Keep both native loops, plus one replaceable frame for all transitions.
        var transient = hasScene && (frame.LidPose >= 0 || frame.LightPose >= 0 || frame.MainsPose >= 0 || frame.Blend.HasValue ||
            frame.Hover is > 0 and < TrayFrame.Lift);
        var index = !hasScene ? frame.Hover * (TrayFrame.Peak + 1) + frame.Glow
            : transient ? TransientPreview
            : frame.Scene + (frame.Hover == 0 ? 0 : TrayFrame.SceneFrames);
        ref var image = ref _previewImages[index];
        if (image is null || transient)
        {
            var old = image;
            image = _readNativePreview?.Invoke(null) ?? TrayIconPainter.Preview(frame);
            TrayPreview.Source = image;
            old?.Dispose();
            return;
        }
        TrayPreview.Source = image;
    }

    private void ClearPreview()
    {
        TrayPreview.Source = null;
        foreach (var image in _previewImages)
        {
            image?.Dispose();
        }
        Array.Clear(_previewImages);
        _previewBasis = null;
    }

    private void RefreshHeader(bool error)
    {
        RefreshPreview();
        var visual = _main.TrayVisual;
        var shared = _main.HasAgentJobs;
        var secondaryPage = AppearancePage.IsVisible || PreferencesHost.IsVisible;
        if (shared)
        {
            RefreshSharedHeader();
        }
        else
        {
            SessionStatus.Text = _main.StatusText;
            SessionDetail.Text = _main.IsProcessSession ? $"{Localization.T("mode.process_end")} · {_main.ActiveOptionsText}"
                : _mode == StartMode.Process ? Localization.T("mode.process_hint")
                : _mode == StartMode.Profiles ? Localization.T("mode.profile_hint")
                : _main.IsSessionActive && !_main.IsTimedSession && _main.ProfileName is null && !_main.OnlyOnMains
                    ? _main.ActiveOptionsText
                : _main.Session.Phase == SessionPhase.Idle ? _main.NextOptionsText : _main.DetailText;
            SessionDetail.IsVisible = !secondaryPage && !error && !string.IsNullOrEmpty(SessionDetail.Text);
        }
        error |= visual.Mark == TrayMark.Recovery;
        SessionError.Text = _main.ErrorText;
        SessionNotice.IsVisible = !string.IsNullOrEmpty(SessionError.Text);
        Terrain.SetAwake(visual.Mark is TrayMark.Unlimited or TrayMark.Timed or TrayMark.Process);
        SessionNotice.Classes.Set("warning", !error);
        SessionNotice.Classes.Set("error", error);
        SessionError.Classes.Set("warning", !error);
        SessionError.Classes.Set("error", error);

        if (!shared)
        {
            var countdown = (_main.IsTimedSession || _main.IsPaused) && _main.RemainingText.Length > 0;
            var text = countdown ? _main.RemainingText
                : _main.IsBusy || error ? _main.StatusText
                : _main.IsPaused ? Localization.T("mode.resume")
                : _main.IsProcessSession ? _main.ProcessLabel
                : _main.IsSessionActive ? Localization.FormatDuration(0)
                : secondaryPage ? Localization.T(PreferencesHost.IsVisible ? "prefs.title" : "theme.title")
                : Localization.T(_mode switch
                {
                    StartMode.Deadline => "panel.until_title",
                    StartMode.Process => "panel.process_title",
                    StartMode.Profiles => "panel.profile_title",
                    _ => "panel.start_for",
                });
            ShowHeading(text, countdown);
        }
    }

    private void RefreshSharedHeader()
    {
        var overview = _main.SharedProtection;
        SessionStatus.Text = overview.Active ? overview.Status : Localization.T("shared.total");
        SessionDetail.Text = overview.Active ? overview.Detail : null;
        SessionDetail.IsVisible = overview.Active && !AppearancePage.IsVisible && !PreferencesHost.IsVisible;
        ShowHeading(overview.Active ? overview.Computer.Text : overview.Status,
            overview.Visual.Mark == TrayMark.Timed);
    }

    private void ShowHeading(string? text, bool countdown)
    {
        SessionHeading.FlowDirection = countdown ? FlowDirection.LeftToRight : FlowDirection;
        if (countdown)
        {
            ShowCountdown(text!);
        }
        else
        {
            ResetCountdownHeight();
            SessionHeading.LineHeight = double.NaN;
            SessionHeading.FontSize = _main.CanStart && !_main.HasAgentJobs ? 22 : 25;
            SessionHeading.Text = text;
        }
        SessionStatus.IsVisible = SessionHeading.Text != SessionStatus.Text;
    }

    /// <summary>Keep the same row and left edge. Tabular figures let the shorter m:ss
    /// format use a larger size without measuring or padding the string on every tick.</summary>
    private void ShowCountdown(string text)
    {
        var small = _compact || AppearancePage.IsVisible || PreferencesHost.IsVisible || _main.HasAgentJobs || _restart;
        var lineHeight = small ? 52 : 68;
        var fontSize = text.Length switch
        {
            <= 5 => small ? 42.3 : 54.25,
            7 => small ? 32 : 41,
            _ => small ? 27 : 35,
        };
        if (SessionHeading.LineHeight != lineHeight || SessionHeading.FontSize > fontSize)
        {
            ResetCountdownHeight();
        }
        else if (SessionHeading.FontSize < fontSize)
        {
            EaseCountdownHeight(SessionHeading.FontSize / fontSize);
        }
        SessionHeading.LineHeight = lineHeight;
        SessionHeading.FontSize = fontSize;
        SessionHeading.Text = text;
    }

    private void RefreshOptions()
    {
        DisplayRow.IsVisible = !_main.IsPaused;
        LidRow.IsVisible = !_main.IsPaused && _main.SupportsClosedLid;
        DisplaySwitch.IsEnabled = LidSwitch.IsEnabled = !_main.IsBusy && !_main.NeedsRecovery;
        // While the system is processing a click keep the knob at the requested position.
        // Only a completed response can confirm or roll back the selection.
        var updating = _main.Session.Phase == SessionPhase.Updating;
        DisplaySwitch.IsChecked = updating ? _main.PreventDisplaySleep : _main.DisplayChecked;
        LidSwitch.IsChecked = updating ? _main.AllowClosedLid : _main.LidChecked;
        var visual = _main.TrayVisual;
        DisplayHint.Text = Localization.T(visual.Display && !_main.EffectiveDisplay ? "shared.screen_held" :
            _main.DisplayChecked ? "panel.screen_on" : "panel.screen_off");
        LidHint.Text = Localization.T(visual.Lid && !_main.EffectiveLid ? "shared.lid_held" :
            _main.EffectiveLid ? "panel.lid_active" : _main.AllowClosedLid ? "panel.lid_on" : "panel.lid_off");
        ShowOptionMismatch(DisplaySwitch, DisplayWarning, DisplayHint, _main.PreventDisplaySleep, _main.EffectiveDisplay);
        ShowOptionMismatch(LidSwitch, LidWarning, LidHint, _main.AllowClosedLid, _main.EffectiveLid);
        var dense = _mode == StartMode.Process;
        var tight = dense || _main.HasAgentJobs || _restart;
        DisplayRow.MinHeight = LidRow.MinHeight = tight ? 44 : 55;
        PowerRow.MinHeight = tight ? 44 : 52;
        PowerHint.IsVisible = !dense;
        if (dense)
        {
            DisplayHint.IsVisible = LidHint.IsVisible = false;
        }
    }

    private void RefreshActions()
    {
        RefreshModes();
        QuickActions.IsEnabled = StartTime.IsEnabled = CanChooseDuration;
        AppearanceButton.IsEnabled = !_main.IsBusy;
        ExtendSession.IsVisible = _main.CanExtend;
        StopSession.IsVisible = _main.CanStop;
        var stop = Localization.T(_main.HasAgentJobs ? "shared.stop" : "menu.stop");
        StopText.Text = stop;
        var afterStop = _main.HasAgentJobs && StopSession.IsVisible ? _main.AgentProtectionAfterManualStop : "";
        RemainingProtection.Text = afterStop;
        RemainingProtection.IsVisible = afterStop.Length > 0;
        AutomationProperties.SetHelpText(StopSession, afterStop);
        AutomationProperties.SetName(StopSession, stop);
        ToolTip.SetTip(StopSession, afterStop.Length > 0 ? afterStop : stop);
        ActiveActions.IsVisible = ExtendSession.IsVisible || StopSession.IsVisible;
        var highlight = !_main.CanRetry && !_restart;
        ExtendSession.Classes.Set("primary", highlight);
        StopSession.Classes.Set("primary", !ExtendSession.IsVisible && highlight);
        CancelSession.IsVisible = _main.CanCancel;
        CancelText.Text = _main.CancelText;
        RetryActions.IsVisible = RetrySession.IsVisible = _main.CanRetry;
        KeepApplied.IsVisible = _main.CanRetry && _main.IsPartial && !_main.PendingLidRestore;
        RetryText.Text = _main.RetryLabel;
        SessionActions.IsVisible = !AppearancePage.IsVisible &&
            (ActiveActions.IsVisible || CancelSession.IsVisible || RetrySession.IsVisible);
    }

    private void ShowOptionMismatch(ToggleSwitch toggle, TextBlock warning, TextBlock hint, bool requested, bool applied)
    {
        warning.IsVisible = _main.IsPartial && requested != applied;
        warning.Text = warning.IsVisible ? Localization.T(applied ? "panel.still_on" : "panel.unavailable") : null;
        hint.IsVisible = !warning.IsVisible;
        AutomationProperties.SetHelpText(toggle, warning.Text ?? hint.Text);
    }

    private void RefreshAgentCountdown(AwakeSession changed)
    {
        if (AgentHost is { IsVisible: true, Content: AgentJobsPanel jobs })
        {
            jobs.RefreshTime(changed);
        }
    }

    private void RefreshCountdown()
    {
        RefreshPreview();
        if (_main.HasAgentJobs)
        {
            RefreshSharedHeader();
            if (PersonalTitle.IsVisible && _main.HasSession)
            {
                PersonalTitle.Text = _main.PersonalTitle;
            }
        }
        else if (_main.IsTimedSession || (_main.IsPaused && _main.RemainingText.Length > 0))
        {
            ShowCountdown(_main.RemainingText);
        }
        RefreshProgress();
    }

    private void RefreshProgress()
    {
        if (!_extensionStart.HasValue)
        {
            DrawProgress(_main.TrayProgress);
        }
    }

    private void RefreshAgentJobs(bool otherPage)
    {
        var restoreFocus = !_main.HasAgentJobs && AgentHost.Content is AgentJobsPanel { ContainsFocus: true };
        AgentHost.IsVisible = !otherPage && _main.HasAgentJobs;
        if (!_main.HasAgentJobs)
        {
            AgentHost.Content = null;
            if (restoreFocus)
            {
                AppearanceButton.Focus(NavigationMethod.Tab);
            }
        }
        else if (AgentHost.IsVisible)
        {
            AgentHost.Content ??= new AgentJobsPanel(_main, target =>
            {
                RefreshLayout();
                Surface.Offset = default;
                StartTransition(target);
            });
            ((AgentJobsPanel)AgentHost.Content).Refresh();
        }
    }

    internal void ShowAgentJobsForExit()
    {
        SetCompact(false);
        Surface.Offset = default;
        (AgentHost.Content as AgentJobsPanel)?.ShowForExit();
        RefreshLayout();
    }

    private void DrawProgress(double? progress)
    {
        Terrain.SetScene(SceneTheme, progress);
        Winter.Progress = progress;
        Surround.SetDepth(progress);
        var showProgress = !_compact && progress.HasValue && !_main.IsBusy && !_main.NeedsRecovery;
        // Winter already shows the time remaining around the moon.
        ProgressBadge.IsVisible = showProgress && !Winter.IsVisible;
        if (showProgress)
        {
            ProgressRing.SweepAngle = Math.Clamp(progress.GetValueOrDefault(), 0, 1) * 360;
        }
    }
}
