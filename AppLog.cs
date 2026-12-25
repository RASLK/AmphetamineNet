using System.Collections.Concurrent;
using System.Text;

namespace AmphetamineNet;

/// <summary>Buffered log — doesn't block UI/heartbeat on every AppendAllText.</summary>
internal static class AppLog
{
    private static readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "amphetamine-net.log");
    private static readonly ConcurrentQueue<(DateTime Timestamp, string Message)> Queue = new();
    private static int _flushScheduled;

    public static void Write(string message)
    {
        // Timestamp formatting happens on the flush thread, off the hot path.
        Queue.Enqueue((DateTime.Now, message));
        ScheduleFlush();
    }

    private static void ScheduleFlush()
    {
        if (Interlocked.CompareExchange(ref _flushScheduled, 1, 0) != 0)
            return;

        ThreadPool.QueueUserWorkItem(static _ => Flush());
    }

    private static void Flush()
    {
        try
        {
            var sb = new StringBuilder();
            while (Queue.TryDequeue(out var entry))
                sb.Append(entry.Timestamp.ToString("O")).Append(' ').AppendLine(entry.Message);

            if (sb.Length > 0)
                File.AppendAllText(Path, sb.ToString());
        }
        catch
        {
            // ignore
        }
        finally
        {
            Interlocked.Exchange(ref _flushScheduled, 0);
            if (!Queue.IsEmpty)
                ScheduleFlush();
        }
    }
}
