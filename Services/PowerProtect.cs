using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace AmphetamineNet.Services;

/// <summary>
/// Authorizes only the two pmset commands needed to change and restore SleepDisabled.
/// </summary>
internal sealed class PowerProtect
{
    private const string SudoersPath = "/etc/sudoers.d/amphetamine-net";
    private const string Sudo = "/usr/bin/sudo";
    private const string Pmset = "/usr/bin/pmset";
    private const int TerminateSignal = 15;
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan AuthorizationTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan TerminationTimeout = TimeSpan.FromSeconds(2);
    private Process? _pendingSleepCommand;

    public bool EnsureInstalled(bool allowAuthorization, Action? prepare, Action? finish, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(SudoersPath) && (!allowAuthorization || !TryInstall(prepare, finish, cancellationToken)))
        {
            return false;
        }

        // Listing an exact command checks policy without running pmset or changing SleepDisabled.
        return CanRunSleepCommand(false, cancellationToken) && CanRunSleepCommand(true, cancellationToken);
    }

    public bool TrySetSleepDisabled(bool disable, CancellationToken cancellationToken, Action? onStarted)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSleepCommandFinished();
        return RunCommand(Sudo, ["-n", "-k", "--", Pmset, "-a", "disablesleep", disable ? "1" : "0"],
            CommandTimeout, cancellationToken, writesSleepSetting: true, onStarted: onStarted);
    }

    public void EnsureSleepCommandFinished()
    {
        if (_pendingSleepCommand is not { } process)
        {
            return;
        }

        if (!TryTerminate(process))
        {
            throw new InvalidOperationException("A macOS power settings command is still running.");
        }

        process.Dispose();
        _pendingSleepCommand = null;
    }

    private bool CanRunSleepCommand(bool disable, CancellationToken cancellationToken) =>
        RunCommand(Sudo, ["-n", "-k", "-l", "--", Pmset, "-a", "disablesleep", disable ? "1" : "0"],
            CommandTimeout, cancellationToken);

    private bool TryInstall(Action? prepare, Action? finish, CancellationToken cancellationToken)
    {
        using var authorization = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        authorization.CancelAfter(AuthorizationTimeout);
        DirectoryInfo? permission = null;
        try
        {
            permission = Directory.CreateTempSubdirectory("amphetamine-net-authorize-");
            using var registration = authorization.Token.Register(() => RemovePermission(permission));
            try
            {
                authorization.Token.ThrowIfCancellationRequested();
                prepare?.Invoke();
                authorization.Token.ThrowIfCancellationRequested();
                var script = CreateAuthorizationScript(permission.FullName, GetUserId());
                return RunCommand("/usr/bin/osascript", ["-e", script], AuthorizationTimeout, authorization.Token) &&
                       File.Exists(SudoersPath);
            }
            finally
            {
                finish?.Invoke();
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            if (permission is not null)
            {
                RemovePermission(permission);
            }
        }
    }

    private static string CreateAuthorizationScript(string permission, uint userId)
    {
        var account = userId.ToString(CultureInfo.InvariantCulture);
        var rule = $"#{account} ALL=(root) NOPASSWD: {Pmset} -a disablesleep 1, {Pmset} -a disablesleep 0";
        var guard = ShellQuote(permission);
        // Validate a root-owned temporary file before publishing it. The hard link never overwrites an existing rule.
        var command = $$"""
            set -eu
            test -d {{guard}}
            tmp=$(/usr/bin/mktemp /etc/sudoers.d/.amphetamine-net.XXXXXXXX)
            trap '/bin/rm -f "$tmp"' EXIT
            /usr/bin/printf '%s\n' {{ShellQuote(rule)}} > "$tmp"
            /bin/chmod 440 "$tmp"
            /usr/sbin/visudo -cf "$tmp"
            test ! -e {{SudoersPath}}
            test -d {{guard}}
            /bin/ln -h "$tmp" {{SudoersPath}}
            """;
        var escaped = command.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
        return $"do shell script \"{escaped}\" with administrator privileges";
    }

    private static string ShellQuote(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static void RemovePermission(DirectoryInfo directory)
    {
        try
        {
            directory.Delete();
        }
        catch (IOException)
        {
            // An authorization that has already been cancelled may have removed the directory.
        }
        catch (UnauthorizedAccessException)
        {
            // The token still prevents the app from proceeding to pmset.
        }
    }

    private bool RunCommand(string executable, string[] arguments, TimeSpan timeout,
        CancellationToken cancellationToken, bool writesSleepSetting = false, Action? onStarted = null)
    {
        var command = new ProcessStartInfo
        {
            FileName = executable,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            command.ArgumentList.Add(argument);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Process? process;
        try
        {
            process = Process.Start(command);
        }
        catch (Win32Exception)
        {
            return false;
        }

        if (process is null)
        {
            return false;
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            onStarted?.Invoke();
            process.StandardInput.Close();
            using var standardOutput = process.StandardOutput;
            using var standardError = process.StandardError;
            _ = DiscardOutputAsync(standardOutput.BaseStream, deadline.Token);
            _ = DiscardOutputAsync(standardError.BaseStream, deadline.Token);
            process.WaitForExitAsync(deadline.Token).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or IOException or Win32Exception)
        {
            if (!TryTerminate(process))
            {
                if (writesSleepSetting)
                {
                    _pendingSleepCommand = process;
                    throw new InvalidOperationException("A macOS power settings command did not stop in time.");
                }

                TryKill(process);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return false;
        }
        finally
        {
            deadline.Cancel();
            if (!ReferenceEquals(process, _pendingSleepCommand))
            {
                process.Dispose();
            }
        }
    }

    private static bool TryTerminate(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return true;
            }

            // sudo forwards SIGTERM to the foreground command and waits for it to exit.
            SendSignal(process.Id, TerminateSignal);
            return process.WaitForExit(TerminationTimeout);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // A late authorization is also stopped by the removed permission directory.
        }
    }

    private static async Task DiscardOutputAsync(Stream stream, CancellationToken cancellationToken)
    {
        try
        {
            await stream.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or IOException)
        {
            // The command result comes from its exit status. Never expose its streams.
        }
    }

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "getuid")]
    private static extern uint GetUserId();

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "kill")]
    private static extern int SendSignal(int pid, int signal);
}
