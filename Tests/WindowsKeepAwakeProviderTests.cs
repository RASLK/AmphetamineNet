using System.ComponentModel;
using AmphetamineNet.Services;
using Microsoft.Win32.SafeHandles;
using Xunit;
using RequestType = AmphetamineNet.Services.WindowsKeepAwakeProvider.RequestType;

namespace AmphetamineNet.Tests;

public sealed class WindowsKeepAwakeProviderTests
{
    [Fact]
    public void DisplayChangesKeepOneSystemRequestAndClearEachSuccessfulSet()
    {
        var native = new PowerRequests();
        using var provider = new WindowsKeepAwakeProvider(native, new ResumeNotifications());

        Assert.False(provider.SupportsClosedLid);
        Assert.Equal(new AppliedAwakeOptions(false, false), provider.Apply(new AwakeOptions(true, false), default));
        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(new AwakeOptions(true, true), default));
        Assert.Equal(new AppliedAwakeOptions(false, true), provider.Apply(new AwakeOptions(false, true), default));
        Assert.Equal(new AppliedAwakeOptions(false, false), provider.Apply(default, default));

        Assert.Equal(new[] { RequestType.SystemRequired, RequestType.DisplayRequired }, native.SetCalls);
        Assert.Equal(new[] { RequestType.DisplayRequired }, native.ClearCalls);
        Assert.False(native.Handles[0].IsClosed);
        Assert.True(native.Handles[1].IsClosed);

        provider.Release();
        provider.Release();

        Assert.Equal(new[] { RequestType.DisplayRequired, RequestType.SystemRequired }, native.ClearCalls);
        Assert.All(native.Handles, handle => Assert.True(handle.IsClosed));
    }

    [Fact]
    public void RejectedDisplayReportsPartialSuccessAndRetryKeepsTheOriginalSystemHandle()
    {
        var native = new PowerRequests { FailSet = RequestType.DisplayRequired };
        using var provider = new WindowsKeepAwakeProvider(native, new ResumeNotifications());

        var result = provider.Apply(new AwakeOptions(false, true), default);
        Assert.False(result.DisplayAwake);
        Assert.False(native.Handles[0].IsClosed);
        Assert.True(native.Handles[1].IsClosed);
        Assert.Empty(native.ClearCalls);

        native.FailSet = null;
        Assert.True(provider.Apply(new AwakeOptions(false, true), default).DisplayAwake);
        Assert.Equal(new[] { RequestType.SystemRequired, RequestType.DisplayRequired, RequestType.DisplayRequired }, native.SetCalls);

        provider.Release();
        Assert.Equal(new[] { RequestType.DisplayRequired, RequestType.SystemRequired }, native.ClearCalls);
        Assert.All(native.Handles, handle => Assert.True(handle.IsClosed));
    }

    [Fact]
    public void RejectedSystemRequestIsNeverReportedAsPartialSuccess()
    {
        var native = new PowerRequests { FailSet = RequestType.SystemRequired };
        using var provider = new WindowsKeepAwakeProvider(native, new ResumeNotifications());
        Assert.Throws<Win32Exception>(() => provider.Apply(new AwakeOptions(false, true), default));
        Assert.Equal(new[] { RequestType.SystemRequired }, native.SetCalls);
        Assert.Empty(native.ClearCalls);
    }

    [Fact]
    public void RejectedDisplayChangeRetainsTheRequestUntilClearSucceeds()
    {
        var native = new PowerRequests { FailClear = RequestType.DisplayRequired };
        using var provider = new WindowsKeepAwakeProvider(native, new ResumeNotifications());
        Assert.True(provider.Apply(new AwakeOptions(false, true), default).DisplayAwake);
        Assert.True(provider.Apply(default, default).DisplayAwake);
        native.FailClear = null;
        Assert.False(provider.Apply(default, default).DisplayAwake);
        Assert.Equal(new[] { RequestType.SystemRequired, RequestType.DisplayRequired }, native.SetCalls);
        Assert.Equal(new[] { RequestType.DisplayRequired, RequestType.DisplayRequired }, native.ClearCalls);
    }

    [Fact]
    public void FailureClearingDisplayStillReleasesBothHandlesAndAllowsNewSession()
    {
        var native = new PowerRequests { FailClear = RequestType.DisplayRequired };
        using var provider = new WindowsKeepAwakeProvider(native, new ResumeNotifications());
        provider.Apply(new AwakeOptions(false, true), default);

        Assert.Throws<Win32Exception>(provider.Release);
        Assert.Equal(new[] { RequestType.DisplayRequired, RequestType.SystemRequired }, native.ClearCalls);
        Assert.All(native.Handles, handle => Assert.True(handle.IsClosed));

        provider.Release();
        Assert.Equal(2, native.ClearCalls.Count);
        provider.Apply(default, default);
        Assert.False(native.Handles[2].IsClosed);
    }

    [Fact]
    public void CancellationBeforeFirstRequestDoesNotReachNativeCode()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);

        Assert.Throws<OperationCanceledException>(() => provider.Apply(default, new CancellationToken(canceled: true)));

        Assert.Empty(native.Handles);
        Assert.Equal(0, notifications.SubscribeCalls);
    }

    [Fact]
    public void CancellationAfterSystemSetLeavesARequestForReleaseOnly()
    {
        using var cancellation = new CancellationTokenSource();
        var native = new PowerRequests { OnSet = _ => cancellation.Cancel() };
        using var provider = new WindowsKeepAwakeProvider(native, new ResumeNotifications());

        Assert.Throws<OperationCanceledException>(() => provider.Apply(new AwakeOptions(false, true), cancellation.Token));
        Assert.Equal(new[] { RequestType.SystemRequired }, native.SetCalls);

        provider.Dispose();
        Assert.Equal(new[] { RequestType.SystemRequired }, native.ClearCalls);
        Assert.True(Assert.Single(native.Handles).IsClosed);
        Assert.Throws<ObjectDisposedException>(() => provider.Apply(default, default));
    }

    [Fact]
    public void ResumeRetiresBothRequestsAndReapplyCreatesOneOfEach()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        var options = new AwakeOptions(false, true);
        var resumed = 0;
        provider.Resumed += (_, _) =>
        {
            Assert.True(provider.RequiresReapply);
            resumed++;
        };
        provider.Apply(options, default);

        native.TerminateRequests();
        notifications.Resume();
        notifications.Resume();

        Assert.Equal(1, resumed);
        Assert.True(provider.RequiresReapply);
        Assert.Equal(0, native.ActiveRequests);
        Assert.All(native.Handles, handle => Assert.False(handle.IsClosed));

        Assert.True(provider.Apply(options, default).DisplayAwake);
        Assert.True(provider.Apply(options, default).DisplayAwake);
        Assert.False(provider.RequiresReapply);
        Assert.Equal(1, notifications.SubscribeCalls);
        Assert.Equal(2, native.ActiveRequests);
        Assert.Equal(new[]
        {
            RequestType.SystemRequired, RequestType.DisplayRequired,
            RequestType.SystemRequired, RequestType.DisplayRequired
        }, native.SetCalls);
        Assert.Empty(native.ClearCalls);
        Assert.All(native.Handles.Take(2), handle => Assert.True(handle.IsClosed));

        provider.Release();
        Assert.Equal(new[] { RequestType.DisplayRequired, RequestType.SystemRequired }, native.ClearCalls);
        Assert.Equal(0, native.ActiveRequests);
        Assert.All(native.Handles, handle => Assert.True(handle.IsClosed));
    }

    [Fact]
    public void QueuedApplyLeavesRetiredRequestsForTheApprovedReapply()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        provider.Apply(default, default);
        native.TerminateRequests();
        notifications.Resume();

        var options = new AwakeOptions(false, true);
        Assert.Null(provider.TryApply(options, default, allowReapply: false));
        Assert.True(provider.RequiresReapply);
        Assert.False(Assert.Single(native.Handles).IsClosed);
        Assert.Equal(RequestType.SystemRequired, Assert.Single(native.SetCalls));
        Assert.Equal(0, native.ActiveRequests);

        Assert.Equal(new AppliedAwakeOptions(false, true), provider.TryApply(options, default, allowReapply: true));
        Assert.False(provider.RequiresReapply);
        Assert.Equal(2, native.ActiveRequests);
        Assert.True(native.Handles[0].IsClosed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedReapplyReportsOnlyProtectionActuallyRestored(bool rejectSystem)
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        var options = new AwakeOptions(false, true);
        provider.Apply(options, default);
        native.TerminateRequests();
        notifications.Resume();

        native.FailSet = rejectSystem ? RequestType.SystemRequired : RequestType.DisplayRequired;
        if (rejectSystem)
        {
            Assert.Throws<Win32Exception>(() => provider.Apply(options, default));
            Assert.Equal(0, native.ActiveRequests);
            Assert.Equal(RequestType.SystemRequired, native.SetCalls[^1]);
        }
        else
        {
            Assert.False(provider.Apply(options, default).DisplayAwake);
            Assert.Equal(1, native.ActiveRequests);
            Assert.Equal(RequestType.DisplayRequired, native.SetCalls[^1]);
        }

        Assert.All(native.Handles.Take(2), handle => Assert.True(handle.IsClosed));
        Assert.True(native.Handles[^1].IsClosed);
        Assert.Empty(native.ClearCalls);
    }

    [Fact]
    public void ResumeDuringApplyRemainsVisibleUntilTheNextApply()
    {
        var notifications = new ResumeNotifications();
        var native = new PowerRequests();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        var options = new AwakeOptions(false, true);
        native.OnSet = type =>
        {
            if (type == RequestType.DisplayRequired)
            {
                native.TerminateRequests();
                notifications.Resume();
            }
        };

        Assert.False(provider.Apply(options, default).DisplayAwake);
        Assert.True(provider.RequiresReapply);
        Assert.Equal(0, native.ActiveRequests);

        native.OnSet = null;
        Assert.True(provider.Apply(options, default).DisplayAwake);
        Assert.False(provider.RequiresReapply);
        Assert.Equal(2, native.ActiveRequests);
    }

    [Fact]
    public void CancelledReapplyNeverCreatesReplacementRequests()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        provider.Apply(new AwakeOptions(false, true), default);
        native.TerminateRequests();
        notifications.Resume();

        Assert.Throws<OperationCanceledException>(() => provider.Apply(default, new CancellationToken(canceled: true)));
        provider.Release();
        notifications.Resume();

        Assert.False(provider.RequiresReapply);
        Assert.Equal(2, native.SetCalls.Count);
        Assert.Empty(native.ClearCalls);
        Assert.All(native.Handles, handle => Assert.True(handle.IsClosed));
    }

    [Fact]
    public void CallbackFromPreviousSessionCannotInvalidateNewRequests()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications();
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        var resumed = 0;
        provider.Resumed += (_, _) => resumed++;
        provider.Apply(default, default);
        var previousResume = notifications.CaptureCallback();
        provider.Release();
        provider.Apply(default, default);

        previousResume();

        Assert.False(provider.RequiresReapply);
        Assert.Equal(0, resumed);
        Assert.Equal(1, native.ActiveRequests);
        Assert.Equal(2, notifications.SubscribeCalls);
        Assert.Equal(1, notifications.DisposeCalls);

        native.TerminateRequests();
        notifications.Resume();
        Assert.True(provider.RequiresReapply);
        Assert.Equal(1, resumed);
    }

    [Fact]
    public void FailedNotificationRegistrationDoesNotApplyPowerRequests()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications { RejectSubscribe = true };
        using var provider = new WindowsKeepAwakeProvider(native, notifications);

        Assert.Throws<Win32Exception>(() => provider.Apply(default, default));
        Assert.Empty(native.Handles);

        notifications.RejectSubscribe = false;
        provider.Apply(default, default);
        Assert.Equal(1, native.ActiveRequests);
    }

    [Fact]
    public void DisposeReleasesTheRequestsAndRetriesUnregistrationAfterFailure()
    {
        var native = new PowerRequests();
        var notifications = new ResumeNotifications { RejectDispose = true };
        using var provider = new WindowsKeepAwakeProvider(native, notifications);
        var resumed = 0;
        provider.Resumed += (_, _) => resumed++;
        provider.Apply(default, default);

        Assert.Throws<Win32Exception>(provider.Dispose);
        notifications.Resume();
        Assert.Equal(0, resumed);
        Assert.False(provider.RequiresReapply);
        Assert.Equal(0, native.ActiveRequests);
        Assert.True(Assert.Single(native.Handles).IsClosed);

        notifications.RejectDispose = false;
        provider.Dispose();
        provider.Dispose();
        Assert.Equal(2, notifications.DisposeCalls);
    }

    private sealed class ResumeNotifications : IWindowsResumeNotifications, IDisposable
    {
        private Action? _resumed;
        public int SubscribeCalls { get; private set; }
        public int DisposeCalls { get; private set; }
        public bool RejectSubscribe { get; set; }
        public bool RejectDispose { get; set; }

        public IDisposable Subscribe(Action resumed)
        {
            SubscribeCalls++;
            if (RejectSubscribe)
            {
                throw new Win32Exception(5);
            }

            _resumed = resumed;
            return this;
        }

        public void Resume() => _resumed?.Invoke();

        public Action CaptureCallback() => Assert.IsType<Action>(_resumed);

        public void Dispose()
        {
            DisposeCalls++;
            if (RejectDispose)
            {
                throw new Win32Exception(5);
            }
        }
    }

    private sealed class PowerRequests : WindowsKeepAwakeProvider.IPowerRequests
    {
        private readonly HashSet<SafeFileHandle> _active = [];

        public List<SafeFileHandle> Handles { get; } = [];
        public List<RequestType> SetCalls { get; } = [];
        public List<RequestType> ClearCalls { get; } = [];
        public RequestType? FailSet { get; set; }
        public RequestType? FailClear { get; set; }
        public Action<RequestType>? OnSet { get; set; }
        public int ActiveRequests => _active.Count(handle => !handle.IsClosed);

        public void TerminateRequests() => _active.Clear();

        public SafeFileHandle Create()
        {
            var handle = new SafeFileHandle(new IntPtr(Handles.Count + 1), ownsHandle: false);
            Handles.Add(handle);
            return handle;
        }

        public void Set(SafeFileHandle request, RequestType type)
        {
            Assert.False(request.IsClosed);
            SetCalls.Add(type);
            if (FailSet == type)
            {
                throw new Win32Exception(5);
            }

            Assert.True(_active.Add(request));
            OnSet?.Invoke(type);
        }

        public void Clear(SafeFileHandle request, RequestType type)
        {
            Assert.False(request.IsClosed);
            ClearCalls.Add(type);
            if (FailClear == type)
            {
                throw new Win32Exception(87);
            }

            _active.Remove(request);
        }
    }
}
