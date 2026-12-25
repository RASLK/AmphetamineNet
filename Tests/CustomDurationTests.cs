using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AmphetamineNet.Services;
using AmphetamineNet.Views;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class CustomDurationTests
{
    [Fact]
    public Task InvalidDurationAnnouncesItsRangeAndCorrectionCanBeSubmittedOnce() => PanelTestSession.RunAsync(() =>
    {
        Localization.SetLanguage("en");
        var dialog = new CustomDurationWindow(45);
        var closed = 0;
        dialog.Closed += (_, _) => closed++;
        dialog.Show();
        try
        {
            var input = Assert.Single(dialog.GetVisualDescendants().OfType<TextBox>());
            var label = Assert.IsType<Label>(AutomationProperties.GetLabeledBy(input));
            Assert.Same(input, label.Target);
            Assert.Equal(Localization.T("custom.prompt"), Assert.IsType<TextBlock>(label.Content).Text);
            Assert.Equal("45", input.Text);

            foreach (var invalid in new[] { "", "0", "-1", "abc", "1441", "11.5", "9999999999999" })
            {
                input.Text = invalid;
                Dispatcher.UIThread.RunJobs();
                dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                Assert.Null(dialog.ResultMinutes);
                Assert.True(input.IsFocused);
                Assert.Equal(Localization.T("custom.invalid"), AutomationProperties.GetHelpText(input));
                Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), text =>
                    text.IsVisible && text.Text == Localization.T("custom.invalid") &&
                    AutomationProperties.GetLiveSetting(text) == AutomationLiveSetting.Assertive);
            }

            Localization.SetLanguage("ru");
            Assert.Equal(Localization.T("custom.prompt"), AutomationProperties.GetName(label));
            Assert.Equal(Localization.T("custom.invalid"), AutomationProperties.GetHelpText(input));

            input.Text = "1440";
            Dispatcher.UIThread.RunJobs();
            Assert.Null(AutomationProperties.GetHelpText(input));
            var start = Assert.Single(dialog.GetVisualDescendants().OfType<Button>(),
                button => button.Content is TextBlock text && text.Text == Localization.T("menu.start"));
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            start.RaiseEvent(new(Button.ClickEvent));
            Assert.Equal(1440, dialog.ResultMinutes);
            Assert.Equal(1, closed);

            var title = dialog.Title;
            Localization.SetLanguage("en");
            Assert.Equal(title, dialog.Title);
        }
        finally
        {
            if (dialog.IsVisible)
            {
                dialog.Close();
            }
        }
    });

    [Fact]
    public Task OneMinuteIsAccepted() => PanelTestSession.RunAsync(() =>
    {
        var dialog = new CustomDurationWindow(1);
        dialog.Show();
        dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.False(dialog.IsVisible);
        Assert.Equal(1, dialog.ResultMinutes);
    });

    [Fact]
    public Task EscapeDoesNotSubmitAPrefilledDuration() => PanelTestSession.RunAsync(() =>
    {
        var dialog = new CustomDurationWindow(1);
        dialog.Show();
        try
        {
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.False(dialog.IsVisible);
            Assert.Null(dialog.ResultMinutes);
        }
        finally
        {
            if (dialog.IsVisible)
            {
                dialog.Close();
            }
        }
    });
}
