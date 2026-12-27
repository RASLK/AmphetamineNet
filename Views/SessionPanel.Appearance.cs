using System.Diagnostics;
using AmphetamineNet.Services;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace AmphetamineNet.Views;

internal sealed partial class SessionPanel
{
    private const int ThemeColumns = 3;
    private const int ThemesPerPage = 2 * ThemeColumns;
    private static readonly string[] ThemeKeys = Appearance.Themes.Where(key => key != "system").ToArray();
    private string[] GalleryKeys => _gallerySection == GallerySection.Favorites ? _favoriteThemeKeys : ThemeKeys;
    private int ThemePageCount => Math.Max(1, (GalleryKeys.Length + ThemesPerPage - 1) / ThemesPerPage);
    // The first slot follows the system. The other slots stay attached while the page changes.
    private readonly List<(ChoiceButton Button, TextBlock Name, ThemeSwatch Preview, Button? Favorite)> _swatches =
        new(ThemesPerPage + 1);
    private readonly DispatcherTimer _frames = new();
    private readonly Stopwatch _sceneTime = new();
    internal TimeProvider TransitionClock { get; set; } = TimeProvider.System;
    private long? _firstFrame;
    private int _paletteDuration;
    private Control? _entering;
    private string? _appliedTheme;
    private TranslateTransform? _slide;
    private double _initialHeightScale;
    private long? _resizeStart;
    private double? _extensionStart;
    private Vector _offset;
    private (SessionPhase Phase, bool Partial, DateTimeOffset? End, bool Display, bool Lid, TrayVisual Visual)? _lastState;
    private int _themePage = -1;

    private bool IsGalleryTransition => _entering == ThemeChoices || _entering == ThemeGallery ||
        _entering == PersonalizationOptions;
    private bool InTransition => _entering is not null || OutgoingTheme.IsVisible;

    private void CreateSwatch(string key, ChoiceButton button)
    {
        var system = key == "system";
        var name = new TextBlock
        {
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var preview = new ThemeSwatch(system, Winter);
        var badge = new Border
        {
            Classes = { "selection-mark" },
            Child = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M1 4 L4 7 L9 1") },
        };
        var caption = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(system ? "Auto,16" : "16,*,16"),
            ColumnSpacing = system ? 4 : 0,
            Children = { name, badge },
        };
        Grid.SetColumn(name, system ? 0 : 1);
        Grid.SetColumn(badge, system ? 1 : 2);
        var artwork = new Grid { Children = { preview } };
        var favorite = system ? null : CreateFavoriteButton(button);
        if (favorite is not null)
        {
            artwork.Children.Add(favorite);
        }
        button.Content = new StackPanel
        {
            Spacing = system ? 9 : 4,
            Orientation = system ? Orientation.Horizontal : Orientation.Vertical,
            HorizontalAlignment = system ? HorizontalAlignment.Center : HorizontalAlignment.Stretch,
            Children = { artwork, caption },
        };
        button.Tag = key;
        button.Classes.Add("panel");
        button.Classes.Add("swatch");
        button.Click += (_, e) =>
        {
            if (ReferenceEquals(e.Source, button) && button.Tag is string theme)
            {
                _main.Theme = theme;
                _galleryDwell.Stop();
                DisplayGalleryPreview(null);
            }
        };
        _swatches.Add((button, name, preview, favorite));
        ObserveGalleryTile(button);
    }

    private void PopulateThemePage(int page)
    {
        if (_themePage == page)
        {
            return;
        }
        CancelGalleryPreview();
        _themePage = page;
        var keys = GalleryKeys.AsSpan(page * ThemesPerPage);
        var count = Math.Min(keys.Length, ThemesPerPage);
        ThemeChoices.RowDefinitions[1].Height = _gallerySection == GallerySection.Favorites && GalleryKeys.Length <= ThemeColumns
            ? new GridLength(0)
            : ThemeChoices.RowDefinitions[0].Height;
        while (ThemeChoices.Children.Count > count)
        {
            _swatches[^1].Preview.ClearImage();
            _swatches.RemoveAt(_swatches.Count - 1);
            ThemeChoices.Children.RemoveAt(ThemeChoices.Children.Count - 1);
        }
        for (var index = 0; index < count; index++)
        {
            if (index < ThemeChoices.Children.Count)
            {
                ThemeChoices.Children[index].Tag = keys[index];
                continue;
            }
            var button = new ChoiceButton();
            CreateSwatch(keys[index], button);
            Grid.SetRow(button, index / ThemeColumns);
            Grid.SetColumn(button, index % ThemeColumns);
            ThemeChoices.Children.Add(button);
        }
        ThemePreviousPage.IsEnabled = page > 0;
        ThemeNextPage.IsEnabled = page + 1 < ThemePageCount;
        UpdateGalleryToolbar();
        TranslateThemeChoices();
        RefreshSwatches();
    }

    private void ChangeThemePage(int direction, NavigationMethod navigation)
    {
        if (!ThemeGallery.IsVisible)
        {
            return;
        }
        var page = _themePage + direction;
        // A mouse or Space press commits on release. Keep its original theme until then.
        if (page < 0 || page >= ThemePageCount ||
            _swatches.Exists(static choice => choice.Button.IsPressed || choice.Favorite?.IsPressed == true))
        {
            return;
        }
        // The favorite button is inside its tile and may disappear on a shorter page.
        var focusedTile = -1;
        var favoriteFocused = false;
        for (var index = 0; index < ThemeChoices.Children.Count; index++)
        {
            if (ThemeChoices.Children[index].IsKeyboardFocusWithin)
            {
                focusedTile = index;
                favoriteFocused = !ThemeChoices.Children[index].IsFocused;
                break;
            }
        }
        var previousFocused = ThemePreviousPage.IsFocused;
        var nextFocused = ThemeNextPage.IsFocused;
        PopulateThemePage(page);
        if (focusedTile >= 0)
        {
            var destination = Math.Min(focusedTile, ThemeChoices.Children.Count - 1);
            var tile = (Button)ThemeChoices.Children[destination];
            // The first swatch is the system theme outside the grid.
            var target = favoriteFocused ? _swatches[destination + 1].Favorite ?? tile : tile;
            target.Focus(navigation);
            // Rebinding the same button need not raise GotFocus a second time.
            if (navigation == NavigationMethod.Directional && tile.IsFocused)
            {
                SetKeyboardGalleryTile(tile);
            }
        }
        else if (previousFocused && !ThemePreviousPage.IsEnabled)
        {
            ThemeNextPage.Focus(navigation);
        }
        else if (nextFocused && !ThemeNextPage.IsEnabled)
        {
            ThemePreviousPage.Focus(navigation);
        }
        else if (navigation == NavigationMethod.Directional && SystemTheme.IsFocused)
        {
            SetKeyboardGalleryTile(SystemTheme);
        }
        StartTransition(ThemeChoices, FlowDirection == FlowDirection.RightToLeft ? -direction : direction);
    }

    private void OnAppearanceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || !ThemeGallery.IsVisible)
        {
            return;
        }
        var onPager = ThemePreviousPage.IsFocused || ThemeNextPage.IsFocused;
        var rtl = FlowDirection == FlowDirection.RightToLeft;
        if (e.Key == Key.PageUp || (onPager && e.Key == (rtl ? Key.Right : Key.Left)))
        {
            ChangeThemePage(-1, NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key == Key.PageDown || (onPager && e.Key == (rtl ? Key.Left : Key.Right)))
        {
            ChangeThemePage(1, NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    private void ClearSwatches()
    {
        foreach (var choice in _swatches)
        {
            choice.Preview.ClearImage();
        }
    }

    private void RefreshSwatches()
    {
        if (ThemeGallery.IsEffectivelyVisible && _previewBasis is { } basis)
        {
            foreach (var choice in _swatches)
            {
                choice.Preview.Update((string)choice.Button.Tag!, basis, _readNativePreview);
            }
        }
    }

    private void OnSystemThemeChanged(object? sender, EventArgs args)
    {
        RefreshSwatches();
        UpdateSurround();
        RefreshProgress();
    }

    private void InitializeAppearance()
    {
        InitializeGalleryMotion();
        AppearanceButton.Click += (_, _) => ShowAppearance(true);
        AppearanceDone.Click += (_, _) => ShowAppearance(false);
        ThemePreviousPage.Click += (_, _) => ChangeThemePage(-1, NavigationMethod.Unspecified);
        ThemeNextPage.Click += (_, _) => ChangeThemePage(1, NavigationMethod.Unspecified);
        AppearancePage.KeyDown += OnAppearanceKeyDown;
        MotionLabel.Target = MotionSwitch;
        MotionSwitch.IsCheckedChanged += (_, _) => _main.AnimationsEnabled = MotionSwitch.IsChecked == true;
        _frames.Tick += OnFrame;
        ApplyAppearance();
    }

    private void TranslateAppearance()
    {
        AppearanceText.Text = Localization.T("theme.short");
        AppearanceDone.Content = Localization.T("theme.done");
        AutomationProperties.SetName(AppearanceButton, AppearanceText.Text);
        MotionText.Text = Localization.T("theme.motion");
        MotionHint.Text = Localization.T("theme.motion_hint");
        AutomationProperties.SetName(MotionSwitch, MotionText.Text);
        AutomationProperties.SetHelpText(MotionSwitch, MotionHint.Text);
        var previous = Localization.T("theme.previous_page");
        var next = Localization.T("theme.next_page");
        AutomationProperties.SetName(ThemePreviousPage, previous);
        AutomationProperties.SetName(ThemeNextPage, next);
        ToolTip.SetTip(ThemePreviousPage, previous);
        ToolTip.SetTip(ThemeNextPage, next);
        TranslatePersonalization();
        TranslateThemeChoices();
    }

    private void TranslateThemeChoices()
    {
        ThemePageIndicator.Text = $"{_themePage + 1} / {ThemePageCount}";
        AutomationProperties.SetName(ThemePageIndicator,
            string.Format(Localization.T("theme.page"), _themePage + 1, ThemePageCount));
        foreach (var choice in _swatches)
        {
            choice.Name.Text = Localization.T("theme." + choice.Button.Tag);
            AutomationProperties.SetName(choice.Button, choice.Name.Text);
        }
        UpdateThemeSelection();
    }

    private void UpdateThemeSelection()
    {
        foreach (var choice in _swatches)
        {
            var selected = Equals(choice.Button.Tag, _main.Theme);
            choice.Button.Classes.Set("selected", selected);
            choice.Button.SetSelection(selected);
            if (choice.Favorite is { } favorite && choice.Button.Tag is string theme)
            {
                UpdateFavoriteButton(choice.Button, favorite, choice.Name.Text!, _favoriteThemeKeys.Contains(theme));
            }
        }
    }

    internal void ShowAppearance(bool open)
    {
        if (open && _main.StartupBlocked)
        {
            return;
        }
        if (open)
        {
            ClosePreferences();
        }
        var navigation = open && AppearanceButton.Classes.Contains(":focus-visible")
            ? NavigationMethod.Tab : NavigationMethod.Unspecified;
        AppearancePage.IsVisible = open;
        if (open)
        {
            if (_swatches.Count == 0)
            {
                InitializePersonalization();
                RefreshPersonalization();
                TranslatePersonalization();
                CreateSwatch("system", SystemTheme);
            }
            ShowGallerySection(GallerySection.Themes);
        }
        Surface.Offset = default;
        RefreshState();
        if (open)
        {
            RefreshSwatches();
            _swatches.First(choice => Equals(choice.Button.Tag, _main.Theme)).Button.Focus(navigation);
        }
        else
        {
            AppearanceButton.Focus();
        }
        StartTransition(PanelBody);
    }

    private void ApplyAppearance()
    {
        var motion = _main.MotionEnabled;
        var themeChanged = _appliedTheme != _main.Theme;
        if (motion && themeChanged && _previewTheme != _main.Theme &&
            MotionSwitch.IsChecked == true && IsVisible &&
            WindowState != WindowState.Minimized && Bounds.Width > 0 && Bounds.Height > 0)
        {
            CapturePalette();
        }
        // A commit of the previewed theme leaves its palette and scenery in place.
        if (themeChanged)
        {
            _galleryDwell.Stop();
            _previewTheme = null;
        }
        _appliedTheme = _main.Theme;
        PanelTheme.Apply(this, DisplayTheme, motion);
        RefreshPreview();
        MotionSwitch.IsChecked = _main.AnimationsEnabled;
        RefreshPersonalization();
        UpdateThemeSelection();
        ApplyIntensity();
        UpdateSky();
        RefreshProgress();
    }

    /// <summary>Keep at most one non-interactive outgoing layer, even on rapid selections.</summary>
    private void CapturePalette(bool preview = false, bool reversing = false)
    {
        if (OutgoingTheme.IsVisible && !reversing)
        {
            return;
        }
        var scale = Math.Min(2, RenderScaling);
        var size = SceneRoot.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        var snapshot = new RenderTargetBitmap(PixelSize.FromSize(size, scale), new Vector(96 * scale, 96 * scale));
        try
        {
            // Rapid choices update the live scene under one image. Only a
            // reversal to the saved theme needs the current blend as its start.
            snapshot.Render(SceneRoot);
        }
        catch (NotSupportedException)
        {
            snapshot.Dispose();
            return;
        }
        if (OutgoingTheme.Source is TransitionImage previous)
        {
            // Replace the frame without re-enabling brush animations in between.
            OutgoingTheme.Source = null;
            previous.Dispose();
            _firstFrame = null;
        }
        else
        {
            FinishTransition();
        }
        _paletteDuration = preview ? 180 : 260;
        OutgoingTheme.Width = size.Width;
        OutgoingTheme.Height = size.Height;
        OutgoingTheme.Source = new TransitionImage(snapshot);
        OutgoingTheme.Opacity = 1;
        // The entire palette already blends. Do not start a second brush
        // animation for every button and toggle underneath the same fade.
        Classes.Set("changingPalette", true);
        OutgoingTheme.IsVisible = true;
    }

    private void AnimateSessionChange()
    {
        var shared = _main.HasAgentJobs ? _main.SharedProtection : default;
        var end = _main.HasAgentJobs ? shared.Computer.Timer?.EndsAt : _main.Session.EndsAt;
        var state = (_main.Session.Phase, _main.IsPartial, End: end, _main.DisplayChecked, _main.LidChecked, shared.Visual);
        if (_lastState != state && _lastState.HasValue && !_main.IsBusy)
        {
            // A switch changes the header, not the pointer targets underneath it.
            // Restart from the visible frame if the user extends twice before the first transition ends.
            var from = Winter.Progress;
            var extending = !_compact &&
                _lastState.Value.Phase == SessionPhase.Active && state.Phase == SessionPhase.Active &&
                state.End > _lastState.Value.End && from < _main.TrayProgress;
            if (extending)
            {
                _extensionStart = null;
            }
            StartTransition(HeaderText);
            if (_entering == HeaderText && extending)
            {
                _extensionStart = from;
            }
        }
        _lastState = state;
    }

    private void UpdateSky()
    {
        var festive = SceneTheme == "newyear";
        Winter.IsVisible = !_compact && festive;
        Winter.IsAwake = _main.TrayVisual.Mark is TrayMark.Unlimited or TrayMark.Timed or TrayMark.Process;
        Sky.IsVisible = !_compact && !festive;
        UpdateSurround();
        UpdateClock();
    }

    private void OnWindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == MaxHeightProperty && IsFlyout)
        {
            RefreshLayout();
        }
        if (e.Property == WindowStateProperty && TrayAnimation != null)
        {
            TrayAnimation.FrameChanged -= ShowTrayFrame;
            if (WindowState != WindowState.Minimized)
            {
                TrayAnimation.FrameChanged += ShowTrayFrame;
            }
        }
        if (e.Property == ActualThemeVariantProperty || e.Property == WindowStateProperty)
        {
            RefreshPreview();
        }
        if (e.Property == WindowStateProperty || e.Property == IsVisibleProperty)
        {
            if (!IsVisible || WindowState == WindowState.Minimized)
            {
                CancelGalleryPreview();
            }
            UpdateClock();
        }
    }

    private void StartTransition(Control target, int direction = 0)
    {
        if (!_main.MotionEnabled || !IsVisible || WindowState == WindowState.Minimized)
        {
            return;
        }
        FinishTransition();
        _entering = target;
        // Keep hit targets fixed and the commands fully visible from the first
        // frame. Only the header needs compositing during the opening fade.
        if (target != Header)
        {
            _offset = direction == 0
                ? new Vector(0, target == HeaderText ? 5 : 12)
                : new Vector(direction * (IsGalleryTransition ? 13 : 26), 0);
            _slide = new TranslateTransform();
            target.RenderTransform = _slide;
        }
        ApplyTransition(1);
        UpdateClock();
    }

    /// <summary>Show the correct digits immediately. Grow them about the line centre without
    /// remeasuring text or disturbing the surrounding controls on each animation frame.</summary>
    private void EaseCountdownHeight(double ratio)
    {
        if (!_main.MotionEnabled || !IsVisible || WindowState == WindowState.Minimized)
        {
            return;
        }
        _initialHeightScale = ratio;
        _resizeStart = null;
        SessionHeading.RenderTransform = new ScaleTransform(1, ratio);
        UpdateClock();
    }

    private void ResetCountdownHeight()
    {
        if (SessionHeading.RenderTransform is not null)
        {
            SessionHeading.RenderTransform = null;
            UpdateClock();
        }
    }

    /// <summary>One UI clock. Run only for a finite transition or visible artwork.</summary>
    private void UpdateClock()
    {
        if (!_main.MotionEnabled || !IsVisible || WindowState == WindowState.Minimized)
        {
            EndMotion();
            return;
        }
        if (Winter.IsVisible || Sky.IsVisible)
        {
            _sceneTime.Start();
        }
        else
        {
            _sceneTime.Stop();
        }
        var animating = InTransition || SessionHeading.RenderTransform is not null || OptionsMoving || FlyoutHeightAnimating;
        if (!_sceneTime.IsRunning && !animating)
        {
            _frames.Stop();
            return;
        }
        _frames.Interval = TimeSpan.FromMilliseconds(animating ? 16 : Winter.IsVisible ? 33 : 42);
        _frames.Start();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        if (_sceneTime.IsRunning)
        {
            var seconds = _sceneTime.Elapsed.TotalSeconds;
            if (Air.IsVisible)
            {
                Air.Animate(seconds);
            }
            if (AppearancePage.IsVisible)
            {
                AnimateGalleryPreview(seconds);
            }
            if (Options.IsVisible)
            {
                AnimateOptions(seconds);
            }
            if (Winter.IsVisible)
            {
                Winter.TimeSeconds = seconds;
            }
            else
            {
                Terrain.Animate(seconds);
            }
        }
        // A tick can also arrive during opening or a palette change. Keep the two effects independent.
        if (SessionHeading.RenderTransform is ScaleTransform digits)
        {
            _resizeStart ??= Stopwatch.GetTimestamp();
            var left = 1 - Stopwatch.GetElapsedTime(_resizeStart.Value).TotalMilliseconds / 180;
            if (left <= 0)
            {
                ResetCountdownHeight();
            }
            else
            {
                digits.ScaleY = 1 - (1 - _initialHeightScale) * left * left;
            }
        }
        AdvanceFlyoutHeight();
        if (!InTransition)
        {
            return;
        }

        // Expensive first layout must not consume the opening animation before the panel can draw.
        _firstFrame ??= TransitionClock.GetTimestamp();
        var duration = OutgoingTheme.IsVisible ? _paletteDuration :
            _entering == Header ? 140 : IsGalleryTransition ? 180 : 280;
        var elapsed = TransitionClock.GetElapsedTime(_firstFrame.Value).TotalMilliseconds / duration;
        if (elapsed >= 1)
        {
            FinishTransition();
            UpdateClock();
            return;
        }

        var remaining = 1 - elapsed;
        // Blend the outgoing and incoming colours with zero slope at both
        // ends. Positional transitions keep their quicker ease-out response.
        ApplyTransition(remaining * remaining * (OutgoingTheme.IsVisible ? 3 - 2 * remaining : 1));
    }

    private void ApplyTransition(double remaining)
    {
        if (_extensionStart is double start && _main.TrayProgress is double target)
        {
            DrawProgress(target + (start - target) * remaining);
        }
        if (_entering == Header)
        {
            Header.Opacity = 1 - .16 * remaining;
        }
        if (_entering is not null && _slide is not null)
        {
            _slide.X = _offset.X * remaining;
            _slide.Y = _offset.Y * remaining;
            _entering.Opacity = 1 - (_entering == HeaderText || IsGalleryTransition ? .28 : .54) * remaining;
        }
        if (OutgoingTheme.IsVisible)
        {
            OutgoingTheme.Opacity = remaining;
        }
    }

    private void FinishTransition()
    {
        if (_extensionStart.HasValue)
        {
            _extensionStart = null;
            DrawProgress(_main.TrayProgress);
        }
        _firstFrame = null;
        if (_entering is not null)
        {
            _entering.Opacity = 1;
            _entering.RenderTransform = null;
            _entering = null;
            _slide = null;
        }
        if (OutgoingTheme.Source is TransitionImage bitmap)
        {
            Classes.Remove("changingPalette");
            OutgoingTheme.IsVisible = false;
            OutgoingTheme.Source = null;
            bitmap.Dispose();
        }
    }

    private void EndMotion()
    {
        _frames.Stop();
        _sceneTime.Stop();
        StopFlyoutHeight();
        ResetOptions();
        PauseGalleryPreview();
        if (!_main.MotionEnabled)
        {
            Terrain.Animate(0);
            Air.Animate(0);
        }
        SessionHeading.RenderTransform = null;
        FinishTransition();
    }

    /// <summary>Avalonia 12.1 samples bitmap source rectangles in pixels. Advertise the
    /// full pixel area so that the previous frame stays aligned on high-DPI displays.</summary>
    private sealed class TransitionImage(RenderTargetBitmap bitmap) : IImage, IDisposable
    {
        public Size Size => new(bitmap.PixelSize.Width, bitmap.PixelSize.Height);

        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect) =>
            context.DrawImage(bitmap, sourceRect, destRect);

        public void Dispose() => bitmap.Dispose();
    }
}
