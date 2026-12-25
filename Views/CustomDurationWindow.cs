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
    private readonly TextBlock _startText;
    private readonly TextBlock _cancelText;
    private bool _completed;

    /// <summary>
    /// Accepted custom duration in minutes
    /// </summary>
    /// <value>Minutes chosen by the user, or null when cancelled</value>
    public int? ResultMinutes { get; private set; }

    /// <summary>
    /// Creates the custom duration dialog
    /// </summary>
    /// <param name="initialMinutes">Initial minutes shown in the input</param>
    public CustomDurationWindow(int? initialMinutes)
    {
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
        var start = new Button { Content = _startText };
        start.Classes.Add("panel");
        start.Classes.Add("primary");
        start.Click += (_, _) => Accept();

        _cancelText = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        var cancel = new Button { Content = _cancelText };
        cancel.Classes.Add("panel");
        cancel.Click += (_, _) => Complete(null);

        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8, Margin = new Thickness(0, 5, 0, 0) };
        Grid.SetColumn(start, 1);
        actions.Children.Add(cancel);
        actions.Children.Add(start);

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
        Localization.LanguageChanged -= OnLanguageChanged;
        base.OnClosed(e);
    }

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
        _startText.Text = Localization.T("menu.start");
        _cancelText.Text = Localization.T("custom.cancel");
        if (_validation.IsVisible)
        {
            SetValidation(Localization.T("custom.invalid"));
        }
    }

    private void Accept()
    {
        if (_completed)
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
        Close();
    }
}
