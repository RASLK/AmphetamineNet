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
        using var provider = new WindowsKeepAwakeProvider(native);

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
        using var provider = new WindowsKeepAwakeProvider(native);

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
        using var provider = new WindowsKeepAwakeProvider(native);
        Assert.Throws<Win32Exception>(() => provider.Apply(new AwakeOptions(false, true), default));
        Assert.Equal(new[] { RequestType.SystemRequired }, native.SetCalls);
        Assert.Empty(native.ClearCalls);
    }

    [Fact]
    public void RejectedDisplayChangeRetainsTheRequestUntilClearSucceeds()
    {
        var native = new PowerRequests { FailClear = RequestType.DisplayRequired };
        using var provider = new WindowsKeepAwakeProvider(native);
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
        using var provider = new WindowsKeepAwakeProvider(native);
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
        using var provider = new WindowsKeepAwakeProvider(native);

        Assert.Throws<OperationCanceledException>(() => provider.Apply(default, new CancellationToken(canceled: true)));

        Assert.Empty(native.Handles);
    }

    [Fact]
    public void CancellationAfterSystemSetLeavesARequestForReleaseOnly()
    {
        using var cancellation = new CancellationTokenSource();
        var native = new PowerRequests { OnSet = cancellation.Cancel };
        using var provider = new WindowsKeepAwakeProvider(native);

        Assert.Throws<OperationCanceledException>(() => provider.Apply(new AwakeOptions(false, true), cancellation.Token));
        Assert.Equal(new[] { RequestType.SystemRequired }, native.SetCalls);

        provider.Dispose();
        Assert.Equal(new[] { RequestType.SystemRequired }, native.ClearCalls);
        Assert.True(Assert.Single(native.Handles).IsClosed);
        Assert.Throws<ObjectDisposedException>(() => provider.Apply(default, default));
    }

    private sealed class PowerRequests : WindowsKeepAwakeProvider.IPowerRequests
    {
        public List<SafeFileHandle> Handles { get; } = [];
        public List<RequestType> SetCalls { get; } = [];
        public List<RequestType> ClearCalls { get; } = [];
        public RequestType? FailSet { get; set; }
        public RequestType? FailClear { get; set; }
        public Action? OnSet { get; init; }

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

            OnSet?.Invoke();
        }

        public void Clear(SafeFileHandle request, RequestType type)
        {
            Assert.False(request.IsClosed);
            ClearCalls.Add(type);
            if (FailClear == type)
            {
                throw new Win32Exception(87);
            }
        }
    }
}
