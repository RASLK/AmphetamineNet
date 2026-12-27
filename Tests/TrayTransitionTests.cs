using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class TrayTransitionTests
{
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    [InlineData(0, false, true)]
    [InlineData(0, true, true)]
    [InlineData(30, true, true)]
    public Task StartUsesOnlyConfirmedOptionsAndLightsTheSettledCover(int minutes, bool display, bool lid) =>
        Run(async (main, clock, tray, _) =>
        {
            main.PreventDisplaySleep = display;
            main.AllowClosedLid = lid;
            await main.StartWithDurationCommand.ExecuteAsync(minutes);
            var active = minutes == 0 ? TrayMark.Unlimited : TrayMark.Timed;
            var first = tray.Current!.Value;
            Assert.Equal(new TrayVisual(active, display, lid), first.Visual);
            Assert.Equal(minutes != 0, first.Compact);
            Assert.Equal(new TrayBlend(TrayMark.Idle, 0), first.Blend);
            Assert.Equal(lid ? 0 : -1, first.LidPose);
            Assert.Equal(display ? 0 : -1, first.LightPose);

            clock.Advance(130);
            await WaitFor(() => tray.Current?.Blend is { Step: > 0 and < TrayFrame.PoseSteps });
            Assert.Equal(lid ? 7 : -1, tray.Current?.LidPose);
            Assert.Equal(display ? lid ? 0 : 12 : -1, tray.Current?.LightPose);
            if (display && lid)
            {
                clock.Advance(440);
                await WaitFor(() => tray.Current?.LightPose == 12);
                Assert.Equal(-1, tray.Current?.LidPose);
                Assert.True(tray.Current?.Visual.Lid);
            }
            clock.Advance(800);
            await WaitFor(() => tray.Current is { Blend: null, LidPose: -1, LightPose: -1 });
            Assert.Equal(first.Visual, tray.Current?.Visual);
        });

    [Theory]
    [InlineData(0, true, true)]
    [InlineData(30, true, true)]
    [InlineData(0, false, false)]
    public Task PowerLossAndReturnKeepTheClockAndReverseFromTheVisiblePose(int minutes, bool display, bool lid) =>
        Run(async (main, clock, tray, power) =>
        {
            main.OnlyOnMains = true;
            main.PreventDisplaySleep = display;
            main.AllowClosedLid = lid;
            await main.StartWithDurationCommand.ExecuteAsync(minutes);
            clock.Advance(850);
            await WaitFor(() => tray.Current is { Blend: null, Mains: true, MainsPose: -1, LightPose: -1, LidPose: -1 });
            var active = tray.Current!.Value;
            power(false);
            await WaitFor(() => main.IsPaused);
            var paused = tray.Current!.Value;
            Assert.Equal(new TrayVisual(TrayMark.Paused), paused.Visual);
            Assert.Equal(new TrayBlend(active.Visual.Mark, 0), paused.Blend);
            Assert.Equal(TrayFrame.PoseSteps, paused.MainsPose);
            Assert.Equal(active.Scene, paused.Scene);
            var remaining = main.Session.Remaining;
            clock.Advance(130);
            await WaitFor(() => tray.Current?.Blend is { Step: 6 });
            Assert.Equal(lid ? TrayFrame.PoseSteps : -1, tray.Current?.LidPose);
            Assert.Equal(display ? 12 : -1, tray.Current?.LightPose);
            clock.Advance(210);
            await WaitFor(() => tray.Current?.Blend is { Step: 16 });
            var intermediate = tray.Current!.Value;
            Assert.Equal(lid ? 17 : -1, intermediate.LidPose);
            Assert.Equal(-1, intermediate.LightPose);
            power(true);
            await WaitFor(() => main.IsSessionActive);
            var reverse = tray.Current!.Value;
            Assert.Equal(active.Visual, reverse.Visual);
            Assert.Equal(new TrayBlend(TrayMark.Paused, 8), reverse.Blend);
            Assert.Equal(intermediate.LidPose, reverse.LidPose);
            Assert.Equal(remaining, main.Session.Remaining);
            clock.Advance(900);
            await WaitFor(() => tray.Current is { Blend: null, LidPose: -1, LightPose: -1, MainsPose: -1 });
            power(false);
            await WaitFor(() => main.IsPaused);
            clock.Advance(900);
            await WaitFor(() => tray.Current is { Blend: null, LidPose: -1, LightPose: -1, MainsPose: -1 });
            Assert.Equal(TrayMark.Paused, tray.Current?.Visual.Mark);
            power(true);
            await WaitFor(() => main.IsSessionActive);
            Assert.Equal(new TrayBlend(TrayMark.Paused, 0), tray.Current?.Blend);
            main.SetReducedMotion(true);
            Assert.Equal(active with { Scene = 0, Glow = 0 }, tray.Current);
            power(false);
            await WaitFor(() => main.IsPaused);
            Assert.True(tray.Current is { Blend: null, LidPose: -1, LightPose: -1, MainsPose: -1, Scene: 0 });
        });

    [Fact]
    public Task RefusedLidIsNeverAnimatedAndPowerAloneDoesNotRestartTheScene() =>
        Run(async (main, clock, tray, _) =>
        {
            main.AllowClosedLid = main.PreventDisplaySleep = true;
            await main.StartWithDurationCommand.ExecuteAsync(0);
            Assert.True(tray.Current is { Visual: { Partial: true, Lid: false }, LidPose: -1, LightPose: 0 });
            clock.Advance(700);
            await WaitFor(() => tray.Current is { Blend: null, LightPose: -1 });
            var scene = tray.Current?.Scene;
            main.OnlyOnMains = true;
            await WaitFor(() => tray.Current?.Mains == true);
            Assert.Equal(scene, tray.Current?.Scene);
            Assert.True(tray.Current is { Blend: null, MainsPose: 0, LidPose: -1, LightPose: -1 });
            clock.Advance(160);
            await WaitFor(() => tray.Current?.MainsPose == 12);
            main.OnlyOnMains = false;
            await WaitFor(() => tray.Current?.Mains == false);
            Assert.Equal(12, tray.Current?.MainsPose);
            clock.Advance(200);
            await WaitFor(() => tray.Current?.MainsPose == -1);
        }, refuseLid: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task RepeatedCommandsWhileClosingRescheduleTheLight(bool cancelLid) =>
        Run(async (main, clock, tray, _) =>
        {
            main.AllowClosedLid = main.PreventDisplaySleep = true;
            await main.StartWithDurationCommand.ExecuteAsync(0);
            clock.Advance(100);
            await WaitFor(() => tray.Current?.LidPose > 0);
            if (cancelLid)
            {
                main.AllowClosedLid = false;
                await WaitFor(() => !main.IsBusy && !main.EffectiveLid);
                clock.Advance(130);
                await WaitFor(() => tray.Current?.LightPose == 12);
                Assert.Equal(-1, tray.Current?.LidPose);
                return;
            }

            main.PreventDisplaySleep = false;
            await WaitFor(() => !main.IsBusy && !main.EffectiveDisplay);
            clock.Advance(100);
            main.PreventDisplaySleep = true;
            await WaitFor(() => !main.IsBusy && main.EffectiveDisplay);
            clock.Advance(130);
            await WaitFor(() => tray.Current?.LidPose == 18);
            Assert.Equal(0, tray.Current?.LightPose);
            clock.Advance(240);
            await WaitFor(() => tray.Current?.LightPose == 12);
            Assert.Equal(-1, tray.Current?.LidPose);
        });

    [Fact]
    public Task StoppingJustAfterResumeDoesNotFlashAnIntermediateGlyph() =>
        Run(async (main, clock, tray, power) =>
        {
            main.OnlyOnMains = main.PreventDisplaySleep = main.AllowClosedLid = true;
            power(false);
            await main.StartWithDurationCommand.ExecuteAsync(0);
            Assert.True(main.IsPaused);
            clock.Advance(900);
            await WaitFor(() => tray.Current?.Blend is null);
            power(true);
            await WaitFor(() => main.IsSessionActive);
            clock.Advance(30);
            await WaitFor(() => tray.Current?.Blend is { Step: > 0 });
            await main.StopSessionCommand.ExecuteAsync(null);
            Assert.Equal(TrayMark.Idle, tray.Current?.Visual.Mark);
            Assert.Equal(TrayMark.Paused, tray.Current?.Blend?.From);
        });

    [Fact]
    public async Task SlowPowerReleaseRetainsTheLastConfirmedCoverThroughPending()
    {
        using var release = new ManualResetEventSlim();
        await Run(async (main, clock, tray, power) =>
        {
            main.OnlyOnMains = main.PreventDisplaySleep = main.AllowClosedLid = true;
            await main.StartWithDurationCommand.ExecuteAsync(0);
            clock.Advance(850);
            await WaitFor(() => tray.Current is { Blend: null, Mains: true, LightPose: -1, LidPose: -1 });
            try
            {
                power(false);
                await WaitFor(() => main.Session.Phase == SessionPhase.Stopping);
                clock.Advance(120);
                await WaitFor(() => tray.Current?.Visual.Mark == TrayMark.Pending);
                Assert.True(tray.Current is { Visual: { Display: true, Lid: true }, Mains: true });
            }
            finally
            {
                release.Set();
            }
            await WaitFor(() => main.IsPaused);
            Assert.True(tray.Current is
            {
                Visual.Mark: TrayMark.Paused, Blend: { From: TrayMark.Pending, Step: 0 },
                LidPose: TrayFrame.PoseSteps, LightPose: TrayFrame.PoseSteps, MainsPose: TrayFrame.PoseSteps,
            });
        }, release: release);
    }

    private static Task Run(Func<MainViewModel, AnimationClock, TrayAnimator, Action<bool>, Task> test,
        bool refuseLid = false, ManualResetEventSlim? release = null) => PanelTestSession.RunAsync(async () =>
    {
        var dir = Directory.CreateTempSubdirectory("tray-motion-");
        var session = new AgentSessionsTests.ManualClock();
        var clock = new AnimationClock();
        var plugged = true;
        using var main = new MainViewModel(new Provider(refuseLid, release),
            new AppSettings(Path.Combine(dir.FullName, "settings.json")) { AnimationsEnabled = true }, session)
            { ReadPower = () => plugged };
        using var tray = new TrayAnimator(main, _ => { }, native: true, clock);
        try
        {
            await test(main, clock, tray, value =>
            {
                plugged = value;
                session.Advance(0);
            });
        }
        finally
        {
            await main.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5));
            dir.Delete(true);
        }
    });

    private static async Task WaitFor(Func<bool> ready)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!ready())
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private sealed class AnimationClock : TimeProvider
    {
        private long _time;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => _time;
        public void Advance(long milliseconds) => _time += milliseconds;
    }

    private sealed class Provider(bool refuseLid, ManualResetEventSlim? release) : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => true;
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken token) =>
            new(options.AllowClosedLid && !refuseLid, options.PreventDisplaySleep);
        public void Release() => release?.Wait(TimeSpan.FromSeconds(8));
        public void Dispose() { }
    }
}
