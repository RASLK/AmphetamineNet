using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;

namespace AmphetamineNet.Views;

/// <summary>
/// Dialog for entering a custom timer duration
/// </summary>
public sealed class CustomDurationWindow : Window
{
    private const int MaximumMinutes = 24 * 60;

    private readonly TextBox _input;
    private readonly Label _label;
    private readonly TextBlock _labelText;
    private readonly TextBlock _validation;
    private readonly Button _start;
    private readonly TextBlock _startText;
    private readonly TextBlock _cancelText;
    private bool _completed;
    private readonly MainViewModel? _sessionOwner;
    private readonly long _revision;
    private readonly bool _editing;

    /// <summary>
    /// Accepted custom duration in minutes
    /// </summary>
    /// <value>Minutes chosen by the user, or null when cancelled</value>
    public int? ResultMinutes { get; private set; }

    /// <summary>
    /// Creates the custom duration dialog
    /// </summary>
    /// <param name="initialMinutes">Initial minutes shown in the input</param>
    public CustomDurationWindow(int? initialMinutes) : this(initialMinutes, null)
    {
    }

    /// <summary>Bind the system tray dialog to the current personal session or idle state.</summary>
    internal static CustomDurationWindow ForSession(MainViewModel main) =>
        new(main.ActiveDurationMinutes ?? main.CustomDurationMinutes, main);

    private CustomDurationWindow(int? initialMinutes, MainViewModel? sessionOwner)
    {
        _sessionOwner = sessionOwner;
        _revision = sessionOwner?.Session.TimingRevision ?? 0;
        _editing = sessionOwner?.CanEditSessionTime == true;
        Width = 352;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        var resources = new Uri("avares://AmphetamineNet/Views/SessionPanelStyles.axaml");
        Styles.Add(new StyleInclude(resources) { Source = resources });
        this.Bind(BackgroundProperty, new DynamicResourceExtension("PanelPaper"));
        this.Bind(ForegroundProperty, new DynamicResourceExtension("PanelInk"));

        _input = new TextBox
        {
            Text = initialMinutes is > 0 and <= MaximumMinutes ? initialMinutes.Value.ToString(CultureInfo.InvariantCulture) : "",
            PlaceholderText = "45",
            FlowDirection = FlowDirection.LeftToRight,
        };
        _input.Classes.Add("panel-input");
        TextInputOptions.SetContentType(_input, TextInputContentType.Digits);
        _labelText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };
        _label = new Label { Target = _input, Content = _labelText, Padding = new Thickness(0) };
        AutomationProperties.SetLabeledBy(_input, _label);
        _validation = new TextBlock { IsVisible = false, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        _validation.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("PanelError"));
        AutomationProperties.SetLiveSetting(_validation, AutomationLiveSetting.Assertive);
        AutomationProperties.SetIsRequiredForForm(_input, true);
        _input.TextChanged += (_, _) => SetValidation(null);

        _startText = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        _start = new Button { Content = _startText };
        _start.Classes.Add("panel");
        _start.Classes.Add("primary");
        _start.Click += (_, _) => Accept();

        _cancelText = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        var cancel = new Button { Content = _cancelText };
        cancel.Classes.Add("panel");
        cancel.Click += (_, _) => Complete(null);

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8, Margin = new Thickness(0, 5, 0, 0) };
        Grid.SetColumn(_start, 1);
        actions.Children.Add(cancel);
        actions.Children.Add(_start);

        Content = new StackPanel
        {
            Margin = new Thickness(22),
            Spacing = 9,
            Children = { _label, _input, _validation, actions },
        };

        AddHandler(KeyDownEvent, OnDialogKeyDown, RoutingStrategies.Tunnel);
        RefreshLanguage();
    }

    protected override void OnOpened(EventArgs e)
    {
        if (_sessionOwner is not null)
        {
            _sessionOwner.MenuChanged += RefreshAvailability;
            RefreshAvailability();
        }
        Localization.LanguageChanged += OnLanguageChanged;
        RefreshLanguage();
        if (Classes.Contains("motion") && Content is Control form)
        {
            form.Opacity = .75;
            form.Transitions = new Transitions
            {
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(160),
                    Easing = new CubicEaseOut(),
                },
            };
            form.Opacity = 1;
        }
        _input.Focus();
        _input.SelectAll();
        base.OnOpened(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _completed = true;
        if (_sessionOwner is not null)
        {
            _sessionOwner.MenuChanged -= RefreshAvailability;
        }
        Localization.LanguageChanged -= OnLanguageChanged;
        base.OnClosed(e);
    }

    // A delayed Enter must not restart an expired timer, overwrite an extension
    // or change a new session that appeared while this window was closing.
    private void RefreshAvailability()
    {
        if (_completed || _sessionOwner is not { } main)
        {
            return;
        }
        if (main.Session.TimingRevision != _revision)
        {
            Complete(null);
            return;
        }

        // A pending change of screen or power options must not discard the typed value.
        _start.IsEnabled = CanApply(main);
        RefreshStartLabel();
    }

    private bool CanApply(MainViewModel main) =>
        main.Session.TimingRevision == _revision && (_editing ? main.CanEditSessionTime : main.CanStart);

    internal Task Submission { get; private set; } = Task.CompletedTask;

    // Start the change in the same UI turn as validation, before closing the
    // dialog can dispatch another edit. The owner observes any async failure.
    private static async Task SubmitAsync(MainViewModel main, int minutes) =>
        await main.SetCustomDurationAndStartAsync(minutes);

    private void OnDialogKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _input.IsFocused)
        {
            e.Handled = true;
            Accept();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Complete(null);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => RefreshLanguage();

    private void RefreshLanguage()
    {
        FlowDirection = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = Localization.T("custom.title");
        _labelText.Text = Localization.T("custom.prompt");
        AutomationProperties.SetName(_label, _labelText.Text);
        AutomationProperties.SetName(_input, _labelText.Text);
        RefreshStartLabel();
        _cancelText.Text = Localization.T("custom.cancel");
        if (_validation.IsVisible)
        {
            SetValidation(Localization.T("custom.invalid"));
        }
    }

    private void RefreshStartLabel() =>
        _startText.Text = !_start.IsEnabled && _sessionOwner is { } main
            ? main.StatusText
            : Localization.T(_editing ? "mode.save_time" : "menu.start");

    private void Accept()
    {
        if (_completed || _sessionOwner is { } main && !CanApply(main))
        {
            return;
        }

        if (!int.TryParse(_input.Text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes is < 1 or > MaximumMinutes)
        {
            SetValidation(Localization.T("custom.invalid"));
            _input.Focus();
            return;
        }

        Complete(minutes);
    }

    private void SetValidation(string? message)
    {
        _validation.IsVisible = message is not null;
        _validation.Text = message;
        _input.Classes.Set("invalid", message is not null);
        AutomationProperties.SetHelpText(_input, message);
    }

    private void Complete(int? minutes)
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        ResultMinutes = minutes;
        if (minutes is { } value && _sessionOwner is { } main)
        {
            Submission = SubmitAsync(main, value);
        }
        Close();
    }
}
