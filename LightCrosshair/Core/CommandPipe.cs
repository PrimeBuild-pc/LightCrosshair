using System.IO.Pipes;
using System.Text;

namespace LightCrosshair.Core;

/// <summary>
/// The command line (<c>LightCrosshair.exe --toggle</c>, for Stream Deck or AutoHotkey) and the pipe it talks to.
/// The UI pipe takes one client at a time, so commands have their own: one line in, one word back, current user only.
/// </summary>
internal sealed class CommandPipe : IDisposable
{
    internal const string Ok = "ok", NotFound = "not_found", Failed = "error";
    /// <summary>Exit codes of the command-line call.</summary>
    internal const int ExitOk = 0, ExitFailed = 1, ExitNotRunning = 2;
    private const int MaxBytes = 1024;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(2), ReplyTimeout = TimeSpan.FromSeconds(10);
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private readonly string _name;
    private readonly Func<string, string?, Task<string>> _run;
    private readonly CancellationTokenSource _stop = new();

    internal Task Completion { get; }

    internal CommandPipe(string name, Func<string, string?, Task<string>> run)
    {
        _name = name; _run = run;
        Completion = Task.Run(async () => { try { await ListenAsync().ConfigureAwait(false); } finally { _stop.Dispose(); } });
    }

    /// <summary>
    /// True when the arguments are a command for the running app. <paramref name="line"/> stays null when the command
    /// is incomplete, so a typo never starts a second copy of the app.
    /// </summary>
    internal static bool TryParse(string[] args, out string? line)
    {
        line = null;
        if (args.Length == 0) return false;
        string flag = args[0].ToLowerInvariant();
        if (flag == "--crosshair")
        {
            if (args.Length == 2 && args[1].Length > 0 && !args[1].Any(char.IsControl) && Utf8.GetByteCount(args[1]) < MaxBytes - 16)
                line = "crosshair " + args[1];
            return true;
        }
        if (flag is not ("--toggle" or "--show" or "--hide" or "--next" or "--previous")) return false;
        if (args.Length == 1) line = flag[2..];
        return true;
    }

    /// <summary>Sends one command and returns the exit code of the process that asked.</summary>
    internal static int Send(string name, string line, int connectMilliseconds = 2000)
    {
        try { return SendAsync(name, line, connectMilliseconds).GetAwaiter().GetResult(); }
        catch (TimeoutException) { return ExitNotRunning; }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or UnauthorizedAccessException or DecoderFallbackException) { return ExitFailed; }
    }

    private static async Task<int> SendAsync(string name, string line, int connectMilliseconds)
    {
        using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(connectMilliseconds).ConfigureAwait(false);
        using var timeout = new CancellationTokenSource(ReplyTimeout);
        await pipe.WriteAsync(Utf8.GetBytes(line + "\n"), timeout.Token).ConfigureAwait(false);
        return await ReadLineAsync(pipe, timeout.Token).ConfigureAwait(false) == Ok ? ExitOk : ExitFailed;
    }

    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken token)
    {
        byte[] buffer = new byte[MaxBytes];
        int count = 0;
        while (count < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(count), token).ConfigureAwait(false);
            if (read == 0) return null;
            count += read;
            int end = Array.IndexOf(buffer, (byte)'\n', 0, count);
            if (end >= 0) return Utf8.GetString(buffer, 0, end).TrimEnd('\r');
        }
        return null;
    }

    private async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                // A silent client must not keep everyone else waiting.
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                timeout.CancelAfter(ReadTimeout);
                if (await ReadLineAsync(pipe, timeout.Token).ConfigureAwait(false) is not { Length: > 0 } line) continue;
                // Running the command and replying get as long as the client waits, not the short read limit.
                timeout.CancelAfter(ReplyTimeout);
                int space = line.IndexOf(' ');
                string reply = await _run(space < 0 ? line : line[..space], space < 0 ? null : line[(space + 1)..]).ConfigureAwait(false);
                await pipe.WriteAsync(Utf8.GetBytes(reply + "\n"), timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or DecoderFallbackException or ObjectDisposedException)
            {
                Program.WriteLog("Command pipe connection ended");
                // Creating the pipe can fail for as long as something else owns the name: do not spin.
                try { await Task.Delay(500, _stop.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
            }
            catch (Exception ex) { Program.LogError(ex, "Command"); }
        }
    }

    public void Dispose()
    {
        try { _stop.Cancel(); }
        catch (ObjectDisposedException) { }
    }
}
