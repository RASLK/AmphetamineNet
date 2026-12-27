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
    [Theory]
    [InlineData("extend")]
    [InlineData("expire")]
    [InlineData("replace")]
    [InlineData("start")]
    [InlineData("acceptedThenExtended")]
    [InlineData("edit")]
    [InlineData("new")]
    public Task TrayDialogOnlyAppliesToItsOriginalSession(string scenario) => PanelTestSession.RunAsync(async () =>
    {
        using var fixture = new AgentSessionsTests.Fixture();
        var main = fixture.Main;
        var editing = scenario is not ("start" or "new");
        if (editing)
        {
            await main.StartWithDurationCommand.ExecuteAsync(10);
        }

        var dialog = CustomDurationWindow.ForSession(main);
        try
        {
            dialog.Show();
            var input = Assert.Single(dialog.GetVisualDescendants().OfType<TextBox>());
            if (editing)
            {
                Assert.Equal("10", input.Text);
            }
            input.Text = "47";
            Dispatcher.UIThread.RunJobs();
            var submit = Assert.Single(dialog.GetVisualDescendants().OfType<Button>(), b =>
                b.Content is TextBlock text && text.Text == Localization.T(editing ? "mode.save_time" : "menu.start"));
            switch (scenario)
            {
                case "acceptedThenExtended":
                    submit.RaiseEvent(new(Button.ClickEvent));
                    Assert.Equal(47, dialog.ResultMinutes);
                    Assert.Equal(TimeSpan.FromMinutes(47), main.Session.Remaining);
                    goto case "extend";
                case "extend":
                    main.Session.Extend();
                    break;
                case "expire":
                    fixture.Clock.Advance(10);
                    using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                    {
                        while (!main.CanStart)
                        {
                            await Task.Delay(5, limit.Token);
                        }
                    }
                    break;
                case "replace":
                    await main.StopSessionCommand.ExecuteAsync(null);
                    goto case "start";
                case "start":
                    await main.StartWithDurationCommand.ExecuteAsync(15);
                    break;
                default:
                    Assert.True(dialog.IsVisible);
                    submit.RaiseEvent(new(Button.ClickEvent));
                    break;
            }

            Assert.False(dialog.IsVisible);
            var expectedEnd = main.Session.EndsAt;
            var expectedChoice = main.SelectedDurationMinutes;
            submit.RaiseEvent(new(Button.ClickEvent));
            await dialog.Submission;
            if (scenario is "edit" or "new")
            {
                Assert.Equal(TimeSpan.FromMinutes(47), main.Session.Remaining);
                Assert.Equal(0, fixture.Native.Releases);
            }
            else
            {
                Assert.Equal(expectedEnd, main.Session.EndsAt);
                Assert.Equal(expectedChoice, main.SelectedDurationMinutes);
                Assert.Equal(scenario != "expire", fixture.Native.Held);
            }
        }
        finally
        {
            if (dialog.IsVisible)
            {
                dialog.Close();
            }
            await main.CloseAsync();
        }
    });

    [Fact]
    public Task TrayDialogRetainsTypedMinutesDuringAnOptionChange() => PanelTestSession.RunAsync(async () =>
    {
        using var fixture = new AgentSessionsTests.Fixture();
        var main = fixture.Main;
        await main.StartWithDurationCommand.ExecuteAsync(10);
        var dialog = CustomDurationWindow.ForSession(main);
        using var ready = new ManualResetEventSlim();
        fixture.Native.BeforeApply = token => ready.Wait(TimeSpan.FromSeconds(5), token);
        try
        {
            dialog.Show();
            var input = Assert.Single(dialog.GetVisualDescendants().OfType<TextBox>());
            input.Text = "47";
            Dispatcher.UIThread.RunJobs();
            main.PreventDisplaySleep = true;
            Assert.True(main.IsBusy);
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            dialog.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.True(dialog.IsVisible);
            Assert.Null(dialog.ResultMinutes);
            Assert.Equal("47", input.Text);
            ready.Set();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (main.IsBusy)
            {
                await Task.Delay(5, timeout.Token);
            }
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            // The accepted change must already be applied before the owner can
            // resume from ShowDialog or a concurrent option update can start.
            Assert.Equal(TimeSpan.FromMinutes(47), main.Session.Remaining);
            await dialog.Submission;
            Assert.True(main.EffectiveDisplay);
            Assert.Equal(0, fixture.Native.Releases);
        }
        finally
        {
            ready.Set();
            if (dialog.IsVisible)
            {
                dialog.Close();
            }
            await main.CloseAsync();
        }
    });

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
