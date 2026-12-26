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
    private static int ThemePageCount => Math.Max(1, (ThemeKeys.Length + ThemesPerPage - 1) / ThemesPerPage);
    // The first slot follows the system. The other slots stay attached while the page changes.
    private readonly List<(Button Button, TextBlock Name, ThemeSwatch Preview)> _swatches = new(ThemesPerPage + 1);
    private readonly DispatcherTimer _frames = new();
    private readonly Stopwatch _sceneTime = new();
    private long? _firstFrame;
    private Control? _entering;
    private string? _appliedTheme;
    private TranslateTransform? _slide;
    private ScaleTransform? _unfold;
    private double _initialHeightScale;
    private long? _resizeStart;
    private double? _extensionStart;
    private Vector _offset;
    private (SessionPhase Phase, bool Partial, DateTimeOffset? End, bool Display, bool Lid, TrayVisual Visual)? _lastState;
    private int _themePage = -1;

    private bool InTransition => _entering is not null || OutgoingTheme.IsVisible;

    private void CreateSwatch(string key, Button button)
    {
        var system = key == "system";
        var name = new TextBlock
        {
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var preview = new ThemeSwatch(system);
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
        button.Content = new StackPanel
        {
            Spacing = system ? 9 : 4,
            Orientation = system ? Orientation.Horizontal : Orientation.Vertical,
            HorizontalAlignment = system ? HorizontalAlignment.Center : HorizontalAlignment.Stretch,
            Children = { preview, caption },
        };
        button.Tag = key;
        button.Classes.Add("panel");
        button.Classes.Add("swatch");
        button.Click += (_, _) => _main.Theme = (string)button.Tag!;
        _swatches.Add((button, name, preview));
        ObserveGalleryTile(button);
    }

    private void PopulateThemePage(int page)
    {
        if (_themePage == page)
        {
            return;
        }
        _themePage = page;
        var keys = ThemeKeys.AsSpan(page * ThemesPerPage);
        var count = Math.Min(keys.Length, ThemesPerPage);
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
            var button = new Button();
            CreateSwatch(keys[index], button);
            Grid.SetRow(button, index / ThemeColumns);
            Grid.SetColumn(button, index % ThemeColumns);
            ThemeChoices.Children.Add(button);
        }
        ThemePreviousPage.IsEnabled = page > 0;
        ThemeNextPage.IsEnabled = page + 1 < ThemePageCount;
        TranslateThemeChoices();
        RefreshSwatches();
    }

    private void ChangeThemePage(int direction, NavigationMethod navigation)
    {
        var page = _themePage + direction;
        // A mouse or Space press commits on release. Keep its original theme until then.
        if (page < 0 || page >= ThemePageCount || _swatches.Exists(static choice => choice.Button.IsPressed))
        {
            return;
        }
        var focusedTile = FocusManager?.GetFocusedElement() is Control focused ? ThemeChoices.Children.IndexOf(focused) : -1;
        var previousFocused = ThemePreviousPage.IsFocused;
        var nextFocused = ThemeNextPage.IsFocused;
        PopulateThemePage(page);
        if (focusedTile >= 0)
        {
            var tile = (Button)ThemeChoices.Children[Math.Min(focusedTile, ThemeChoices.Children.Count - 1)];
            tile.Focus(navigation);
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
        StartTransition(ThemeChoices, FlowDirection == FlowDirection.RightToLeft ? -direction : direction);
    }

    private void OnAppearanceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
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
        if (AppearancePage.IsVisible && _previewBasis is { } basis)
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
        ThemePager.IsVisible = ThemePageCount > 1;
        MotionLabel.Target = MotionSwitch;
        MotionSwitch.IsCheckedChanged += (_, _) => _main.AnimationsEnabled = MotionSwitch.IsChecked == true;
        _frames.Tick += OnFrame;
        ApplyAppearance();
    }

    private void TranslateAppearance()
    {
        AppearanceText.Text = Localization.T("theme.short");
        AppearanceHeading.Text = Localization.T("theme.title");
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
            AutomationProperties.SetItemStatus(choice.Button, selected ? Localization.T("theme.selected") : "");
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
                CreateSwatch("system", SystemTheme);
            }
            PopulateThemePage(Math.Max(0, Array.IndexOf(ThemeKeys, _main.Theme)) / ThemesPerPage);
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
        if (motion && _appliedTheme != _main.Theme && MotionSwitch.IsChecked == true && IsVisible &&
            WindowState != WindowState.Minimized && Bounds.Width > 0 && Bounds.Height > 0)
        {
            CapturePalette();
        }
        PanelTheme.Apply(this, _main.Theme, motion);
        _appliedTheme = _main.Theme;
        RefreshPreview();
        MotionSwitch.IsChecked = _main.AnimationsEnabled;
        UpdateThemeSelection();
        UpdateSky();
        RefreshProgress();
    }

    /// <summary>Capture only on explicit palette changes. The outgoing layer cannot intercept input.</summary>
    private void CapturePalette()
    {
        var scale = Math.Min(2, RenderScaling);
        var size = SceneRoot.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        var snapshot = new RenderTargetBitmap(PixelSize.FromSize(size, scale), new Vector(96 * scale, 96 * scale));
        try
        {
            // On rapid clicks the last frame still includes the previous overlay.
            snapshot.Render(SceneRoot);
        }
        catch (NotSupportedException)
        {
            snapshot.Dispose();
            return;
        }
        FinishTransition();
        OutgoingTheme.Width = size.Width;
        OutgoingTheme.Height = size.Height;
        OutgoingTheme.Source = new TransitionImage(snapshot);
        OutgoingTheme.Opacity = 1;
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
        var festive = _main.Theme == "newyear";
        Winter.IsVisible = !_compact && festive;
        Winter.IsAwake = _main.TrayVisual.Mark is TrayMark.Unlimited or TrayMark.Timed or TrayMark.Process;
        Sky.IsVisible = !_compact && !festive;
        UpdateSurround();
        UpdateClock();
    }

    private void OnWindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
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
        if (target == FlyoutRoot)
        {
            // Open from the arrow. The final window bounds and hit targets are set before showing.
            target.RenderTransformOrigin = new RelativePoint(
                Math.Clamp((_anchor.Center.X - Position.X) / (_screenScale * Width), 0, 1),
                _below ? 0 : 1, RelativeUnit.Relative);
            _unfold = new ScaleTransform();
            target.RenderTransform = _unfold;
        }
        else
        {
            _offset = direction == 0
                ? new Vector(0, target == HeaderText ? 5 : 12)
                : new Vector(direction * (target == ThemeChoices ? 13 : 26), 0);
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
        var animating = InTransition || SessionHeading.RenderTransform is not null || OptionsMoving;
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
            Air.Animate(seconds);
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
        if (!InTransition)
        {
            return;
        }

        // Expensive first layout must not consume the opening animation before the panel can draw.
        _firstFrame ??= Stopwatch.GetTimestamp();
        var duration = OutgoingTheme.IsVisible ? 340 : _entering == ThemeChoices ? 180 : 280;
        var elapsed = Stopwatch.GetElapsedTime(_firstFrame.Value).TotalMilliseconds / duration;
        if (elapsed >= 1)
        {
            FinishTransition();
            UpdateClock();
            return;
        }

        var remaining = 1 - elapsed;
        ApplyTransition(remaining * remaining);
    }

    private void ApplyTransition(double remaining)
    {
        if (_extensionStart is double start && _main.TrayProgress is double target)
        {
            DrawProgress(target + (start - target) * remaining);
        }
        if (_entering is not null && _unfold is not null)
        {
            _unfold.ScaleX = 1 - .08 * remaining;
            _unfold.ScaleY = 1 - .16 * remaining;
            _entering.Opacity = 1 - .38 * remaining;
        }
        if (_entering is not null && _slide is not null)
        {
            _slide.X = _offset.X * remaining;
            _slide.Y = _offset.Y * remaining;
            _entering.Opacity = 1 - (_entering == HeaderText || _entering == ThemeChoices ? .28 : .54) * remaining;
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
            _unfold = null;
        }
        if (OutgoingTheme.Source is TransitionImage bitmap)
        {
            OutgoingTheme.IsVisible = false;
            OutgoingTheme.Source = null;
            bitmap.Dispose();
        }
    }

    private void EndMotion()
    {
        _frames.Stop();
        _sceneTime.Stop();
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
