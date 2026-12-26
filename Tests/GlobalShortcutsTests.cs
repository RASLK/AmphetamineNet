using Avalonia.Threading;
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
                registration.Connect);
            Assert.NotNull(shortcuts);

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
            using var shortcuts = GlobalShortcuts.TryRegister(() => calls++, () => calls++, registration.Connect);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(shortcuts);
            Assert.Equal(new[] { GlobalShortcut.Toggle }, registration.Released);
            Assert.Equal(1, registration.Disposals);
            Assert.Equal(0, calls);
        });

    [Fact]
    public Task DisposeReleasesBothAndCancelsQueuedActivation() =>
        PanelTestSession.RunAsync(() =>
        {
            var registration = new FakeRegistration();
            var received = new List<GlobalShortcut>();
            var shortcuts = GlobalShortcuts.TryRegister(
                () => received.Add(GlobalShortcut.Toggle), () => received.Add(GlobalShortcut.Extend),
                registration.Connect);
            Assert.NotNull(shortcuts);

            registration.Activate(GlobalShortcut.Toggle);
            shortcuts.Dispose();
            shortcuts.Dispose();

            var nextRegistration = new FakeRegistration();
            using var nextShortcuts = GlobalShortcuts.TryRegister(
                () => received.Add(GlobalShortcut.Toggle), () => received.Add(GlobalShortcut.Extend),
                nextRegistration.Connect);
            Assert.NotNull(nextShortcuts);
            nextRegistration.Activate(GlobalShortcut.Extend);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(new[] { GlobalShortcut.Toggle, GlobalShortcut.Extend }, registration.Released);
            Assert.Equal(1, registration.Disposals);
            Assert.Equal(new[] { GlobalShortcut.Extend }, received);
        });

    private sealed class FakeRegistration : IGlobalShortcutRegistration
    {
        private readonly List<GlobalShortcut> _registered = [];
        private Action<GlobalShortcut>? _activated;

        public bool FailExtend { get; init; }
        public bool MissingEntryPoint { get; init; }
        public int Disposals { get; private set; }
        public List<GlobalShortcut> Released { get; } = [];

        public IGlobalShortcutRegistration Connect(Action<GlobalShortcut> activated)
        {
            _activated = activated;
            return this;
        }

        public bool TryRegister(GlobalShortcut shortcut)
        {
            if (shortcut == GlobalShortcut.Extend && FailExtend)
            {
                Activate(GlobalShortcut.Toggle);
                if (MissingEntryPoint)
                {
                    throw new EntryPointNotFoundException();
                }

                return false;
            }

            _registered.Add(shortcut);
            return true;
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
