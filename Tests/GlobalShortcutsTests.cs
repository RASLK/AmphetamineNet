using Avalonia.Threading;
using AmphetamineNet.Native;
using AmphetamineNet.Services;

namespace AmphetamineNet.Tests;

[Collection(PanelTestSession.CollectionName)]
public sealed class GlobalShortcutsTests
{
    [Fact]
    public Task SuccessfulRegistrationDispatchesBothActionsOnUiThread() =>
        PanelTestSession.RunAsync(async () =>
        {
            var received = new List<GlobalShortcut>();
            var registration = new FakeRegistration();
            using var shortcuts = GlobalShortcuts.TryRegister(
                () =>
                {
                    Dispatcher.UIThread.VerifyAccess();
                    received.Add(GlobalShortcut.Toggle);
                },
                () =>
                {
                    Dispatcher.UIThread.VerifyAccess();
                    received.Add(GlobalShortcut.Extend);
                },
                out var failure,
                registration.Connect);
            Assert.NotNull(shortcuts);
            Assert.Null(failure);

            await Task.Run(() =>
            {
                registration.Activate(GlobalShortcut.Toggle);
                registration.Activate(GlobalShortcut.Extend);
            });
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(new[] { GlobalShortcut.Toggle, GlobalShortcut.Extend }, received);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailureOfSecondRegistrationReleasesTheFirst(bool missingEntryPoint) =>
        PanelTestSession.RunAsync(() =>
        {
            var registration = new FakeRegistration { FailExtend = true, MissingEntryPoint = missingEntryPoint };
            int calls = 0;
            using var shortcuts = GlobalShortcuts.TryRegister(() => calls++, () => calls++, out var failure, registration.Connect);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(shortcuts);
            Assert.Equal(missingEntryPoint ? new(nameof(EntryPointNotFoundException)) :
                FakeRegistration.ExtendConflict with { Shortcut = GlobalShortcut.Extend }, failure);
            Assert.Equal(new[] { GlobalShortcut.Toggle }, registration.Released);
            Assert.Equal(1, registration.Disposals);
            Assert.Equal(0, calls);
        });

    [Fact]
    public Task ConflictOnFirstRegistrationIdentifiesToggleAndSkipsExtend() =>
        PanelTestSession.RunAsync(() =>
        {
            var registration = new FakeRegistration { FailToggle = true };
            using var shortcuts = GlobalShortcuts.TryRegister(() => { }, () => { }, out var failure, registration.Connect);

            Assert.Null(shortcuts);
            Assert.True(failure?.Conflict);
            Assert.Equal(GlobalShortcut.Toggle, failure?.Shortcut);
            Assert.Empty(registration.Released);
            Assert.Equal(1, registration.Disposals);
        });

    [Fact]
    public void CarbonPressesRepeatOnlyAfterReleaseOfTheSameShortcut()
    {
        var received = new List<GlobalShortcut>();
        using var mac = new GlobalShortcutsMac(received.Add);
        mac.HandleKeyState(GlobalShortcut.Toggle, pressed: false);
        mac.HandleKeyState(GlobalShortcut.Toggle, pressed: true);
        mac.HandleKeyState(GlobalShortcut.Toggle, pressed: true);
        mac.HandleKeyState(GlobalShortcut.Extend, pressed: true);
        mac.HandleKeyState(GlobalShortcut.Extend, pressed: true);
        mac.HandleKeyState(GlobalShortcut.Toggle, pressed: false);
        mac.HandleKeyState(GlobalShortcut.Toggle, pressed: true);
        mac.HandleKeyState(GlobalShortcut.Extend, pressed: true);
        mac.HandleKeyState(GlobalShortcut.Extend, pressed: false);
        mac.HandleKeyState(GlobalShortcut.Extend, pressed: true);

        Assert.Equal(new[] { GlobalShortcut.Toggle, GlobalShortcut.Extend, GlobalShortcut.Toggle, GlobalShortcut.Extend }, received);
    }

    [Fact]
    public Task DisposeReleasesBothAndCancelsQueuedActivation() =>
        PanelTestSession.RunAsync(() =>
        {
            var registration = new FakeRegistration();
            var received = new List<GlobalShortcut>();
            var shortcuts = GlobalShortcuts.TryRegister(
                () => received.Add(GlobalShortcut.Toggle), () => received.Add(GlobalShortcut.Extend),
                out _,
                registration.Connect);
            Assert.NotNull(shortcuts);

            registration.Activate(GlobalShortcut.Toggle);
            shortcuts.Dispose();
            shortcuts.Dispose();

            var nextRegistration = new FakeRegistration();
            using var nextShortcuts = GlobalShortcuts.TryRegister(
                () => received.Add(GlobalShortcut.Toggle), () => received.Add(GlobalShortcut.Extend),
                out _,
                nextRegistration.Connect);
            Assert.NotNull(nextShortcuts);
            nextRegistration.Activate(GlobalShortcut.Extend);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(new[] { GlobalShortcut.Toggle, GlobalShortcut.Extend }, registration.Released);
            Assert.Equal(1, registration.Disposals);
            Assert.Equal(new[] { GlobalShortcut.Extend }, received);
        });

    internal sealed class FakeRegistration : IGlobalShortcutRegistration
    {
        internal static readonly ShortcutRegistrationFailure ExtendConflict = new("RegisterEventHotKey (E)", -9878, true);
        private readonly List<GlobalShortcut> _registered = [];
        private Action<GlobalShortcut>? _activated;

        public bool FailExtend { get; set; }
        public bool FailToggle { get; init; }
        public bool MissingEntryPoint { get; init; }
        public int Disposals { get; private set; }
        public List<GlobalShortcut> Released { get; } = [];

        public IGlobalShortcutRegistration Connect(Action<GlobalShortcut> activated)
        {
            _activated = activated;
            return this;
        }

        public ShortcutRegistrationFailure? Register(GlobalShortcut shortcut)
        {
            if (shortcut == GlobalShortcut.Toggle && FailToggle)
            {
                return new("RegisterEventHotKey (A)", -9878, true);
            }

            if (shortcut == GlobalShortcut.Extend && FailExtend)
            {
                Activate(GlobalShortcut.Toggle);
                if (MissingEntryPoint)
                {
                    throw new EntryPointNotFoundException();
                }

                return ExtendConflict;
            }

            _registered.Add(shortcut);
            return null;
        }

        public void Activate(GlobalShortcut shortcut) => _activated?.Invoke(shortcut);

        public void Dispose()
        {
            Disposals++;
            Released.AddRange(_registered);
            _registered.Clear();
        }
    }
}
