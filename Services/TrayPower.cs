namespace AmphetamineNet.Services;

/// <summary>Samples power off the UI thread when the tray’s existing animation needs it.</summary>
internal sealed class TrayPower(Func<bool?> read) : IThreadPoolWorkItem
{
    internal const double RefreshSeconds = 15;
    private double _nextRead;
    private bool _reading;
    private bool _onBattery;

    internal bool IsCachedThrough(double now) => now < _nextRead && !Volatile.Read(ref _reading);

    internal bool IsOnBattery(double now)
    {
        if (now >= _nextRead && !Volatile.Read(ref _reading))
        {
            _nextRead = now + RefreshSeconds;
            Volatile.Write(ref _reading, true);
            if (!ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false))
            {
                Volatile.Write(ref _reading, false);
            }
        }

        return Volatile.Read(ref _onBattery);
    }

    void IThreadPoolWorkItem.Execute()
    {
        try
        {
            Volatile.Write(ref _onBattery, read() == false);
        }
        catch (Exception error)
        {
            Volatile.Write(ref _onBattery, false);
            AppLog.Write($"Tray power status unavailable ({error.GetType().Name}).");
        }
        finally
        {
            Volatile.Write(ref _reading, false);
        }
    }
}
