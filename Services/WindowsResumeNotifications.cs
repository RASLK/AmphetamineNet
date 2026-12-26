using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AmphetamineNet.Services;

internal interface IWindowsResumeNotifications
{
    IDisposable Subscribe(Action resumed);
}

internal sealed class WindowsResumeNotifications : IWindowsResumeNotifications
{
    private const uint DeviceNotifyCallback = 2;
    private const uint ApmResumeAutomatic = 0x12;
    private const uint ErrorUnhandledException = 574;

    // Keep the entry point alive even if Windows delivers a callback during unregistration.
    // The context is a lookup key, so late callbacks never dereference freed managed memory.
    private static readonly NotificationCallback Callback = OnPowerNotification;
    private static readonly ConcurrentDictionary<nint, Action> Subscriptions = new();
    private static long _lastSubscriptionId;

    public IDisposable Subscribe(Action resumed)
    {
        var id = (nint)Interlocked.Increment(ref _lastSubscriptionId);
        Subscriptions[id] = resumed;
        try
        {
            var parameters = new SubscribeParameters(Callback, id);
            var error = PowerRegisterSuspendResumeNotification(DeviceNotifyCallback, in parameters, out var registration);
            if (error != 0)
            {
                throw new Win32Exception((int)error, $"{nameof(PowerRegisterSuspendResumeNotification)} failed (Win32 error {error}).");
            }

            return new Registration(id, registration);
        }
        catch
        {
            Subscriptions.TryRemove(id, out _);
            throw;
        }
    }

    private static uint OnPowerNotification(nint context, uint type, nint setting)
    {
        // User interaction may also trigger PBT_APMRESUMESUSPEND for the same wake.
        if (type != ApmResumeAutomatic || !Subscriptions.TryGetValue(context, out var resumed))
        {
            return 0;
        }

        try
        {
            resumed();
            return 0;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Windows wake notification failed ({ex.GetType().Name}).");
            return ErrorUnhandledException;
        }
    }

    private sealed class Registration(nint id, nint handle) : IDisposable
    {
        private nint _handle = handle;

        public void Dispose()
        {
            if (_handle == 0)
            {
                return;
            }

            Subscriptions.TryRemove(id, out _);
            var error = PowerUnregisterSuspendResumeNotification(_handle);
            if (error != 0)
            {
                throw new Win32Exception((int)error, $"{nameof(PowerUnregisterSuspendResumeNotification)} failed (Win32 error {error}).");
            }

            _handle = 0;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NotificationCallback(nint context, uint type, nint setting);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct SubscribeParameters(NotificationCallback callback, nint context)
    {
        [MarshalAs(UnmanagedType.FunctionPtr)]
        public readonly NotificationCallback Callback = callback;
        public readonly nint Context = context;
    }

    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerRegisterSuspendResumeNotification(uint flags, in SubscribeParameters parameters, out nint registration);

    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerUnregisterSuspendResumeNotification(nint registration);
}
