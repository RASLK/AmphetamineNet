using AmphetamineNet.Services;
using AmphetamineNet.ViewModels;
using AmphetamineNet.Views;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class TrayEnergyTests
{
    [Theory]
    [InlineData((int)TrayMark.Idle, 0, 0, 125, 250)]
    [InlineData((int)TrayMark.Timed, 0, 0, 1000d / 12, 1000d / 6)]
    [InlineData((int)TrayMark.Pending, 0, 0, 75, 75)]
    [InlineData((int)TrayMark.Idle, -1, 0, 500, 750)]
    [InlineData((int)TrayMark.Timed, -1, 3, 650, 650)]
    [InlineData((int)TrayMark.Pending, -1, 3, 500, 500)]
    public void OnlyBackgroundMotionUsesTheSlowerCadence(int mark, int scene, double phase, double mains, double battery)
    {
        var basis = new TrayFrame(new((TrayMark)mark, false, false, false), "light", 16, false, Scene: scene);
        Assert.Equal(mains, TrayAnimator.NextTick(basis, phase, false, false, false).TotalMilliseconds, 3);
        Assert.Equal(battery, TrayAnimator.NextTick(basis, phase, false, false, true).TotalMilliseconds, 3);
        Assert.Equal(scene < 0 ? 25 : 22, TrayAnimator.NextTick(basis, phase, true, false, true).TotalMilliseconds);
        Assert.Equal(16, TrayAnimator.NextTick(basis, phase, true, true, true).TotalMilliseconds);
    }

    [Fact]
    public async Task PowerIsCachedAndMainsOrAnUnknownReadingRestoreNormalCadence()
    {
        var reads = 0;
        var power = new TrayPower(() => Interlocked.Increment(ref reads) switch
        {
            1 or 3 => false,
            2 => true,
            _ => null,
        });

        await WaitFor(() => power.IsOnBattery(0));
        Assert.True(power.IsOnBattery(TrayPower.RefreshSeconds - .01));
        Assert.Equal(1, Volatile.Read(ref reads));
        await WaitFor(() => !power.IsOnBattery(TrayPower.RefreshSeconds));
        Assert.Equal(2, Volatile.Read(ref reads));
        await WaitFor(() => power.IsOnBattery(2 * TrayPower.RefreshSeconds));
        await WaitFor(() => !power.IsOnBattery(3 * TrayPower.RefreshSeconds));
        Assert.Equal(4, Volatile.Read(ref reads));
    }

    [Fact]
    public Task BatteryModePreservesImmediateStatusCountdownAndInteractiveMotion() =>
        PanelTestSession.RunAsync(async () =>
        {
            var dir = Directory.CreateTempSubdirectory("tray-energy-");
            var provider = new FakeProvider();
            using var model = new MainViewModel(provider, new AppSettings(Path.Combine(dir.FullName, "settings.json"))
            {
                AnimationsEnabled = true, ShowTrayTimer = true,
            }) { ReadPower = () => false };
            using var tray = new TrayAnimator(model, _ => { }, native: true);
            try
            {
                await WaitFor(() => tray.IsSavingPower);
                await model.StartWithDurationCommand.ExecuteAsync(15);
                var end = model.Session.EndsAt;
                var countdown = model.TrayTimer;
                Assert.NotEmpty(countdown);
                Assert.True(tray.Current?.Compact);
                Assert.Equal(TrayMark.Timed, tray.Current?.Visual.Mark);

                tray.SetHovered(true);
                Assert.False(tray.IsSavingPower);
                await WaitFor(() => tray.Current?.Hover == TrayFrame.Lift);
                tray.SetHovered(false);
                await WaitFor(() => tray.IsSavingPower);
                Assert.Equal(0, tray.Current?.Hover);

                static void Preview(TrayFrame _) { }
                tray.FrameChanged += Preview;
                await WaitFor(() => !tray.IsSavingPower);
                tray.FrameChanged -= Preview;
                await WaitFor(() => tray.IsSavingPower);
                await WaitFor(() => model.TrayTimer != countdown);
                Assert.Equal(end, model.Session.EndsAt);

                model.SetReducedMotion(true);
                Assert.False(tray.IsSavingPower);
                Assert.Equal(0, tray.Current?.Scene);
                Assert.True(tray.Current?.Compact);

                await model.StopSessionCommand.ExecuteAsync(null);
                Assert.Equal(TrayMark.Idle, tray.Current?.Visual.Mark);
                Assert.Empty(model.TrayTimer);
                Assert.False(tray.Current?.Compact);
            }
            finally
            {
                await model.CloseAsync().WaitAsync(TimeSpan.FromSeconds(5));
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

    private sealed class FakeProvider : IKeepAwakeProvider
    {
        public bool SupportsClosedLid => false;
        public AppliedAwakeOptions Apply(AwakeOptions options, CancellationToken cancellationToken) =>
            new(false, options.PreventDisplaySleep);
        public void Release() { }
        public void Dispose() { }
    }
}
