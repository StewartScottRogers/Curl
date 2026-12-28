using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// One transfer's conversation with a helper, git's remote-helper model adapted (ADR-1142): Curl sends
/// <c>capabilities</c> and reads the helper's capability lines up to an empty one ("Capabilities"), then sends
/// <c>get &lt;url&gt;</c>, or <c>put &lt;url&gt;</c> followed by the upload, and closes the helper's input
/// ("Commands"); the helper answers <c>ok</c> and the body up to the end of its output, or <c>error &lt;message&gt;</c>.
/// </summary>
/// <param name="helper">The running helper.</param>
/// <param name="context">The transfer.</param>
/// <param name="helperName">The helper program's file name, for messages.</param>
/// <param name="output">Where the body is written.</param>
internal sealed class HelperExchange(IHelperProcess helper, ITransferContext context, string helperName, Stream output)
{
    /// <summary>The longest line a helper may send before its body, in bytes.</summary>
    internal const int MaximumLineLength = 8192;

    private const string Get = "get";

    private const string Put = "put";

    private const string ErrorReply = "error";

    /// <summary>Gets the helper program's file name.</summary>
    internal string HelperName => helperName;

    /// <summary>Runs the conversation.</summary>
    /// <returns>The transfer's outcome.</returns>
    /// <exception cref="HelperProtocolException">The helper broke the protocol or reported a failure.</exception>
    /// <exception cref="IOException">A pipe to the helper broke.</exception>
    internal async ValueTask<TransferResult> RunAsync()
    {
        context.Progress.ReportTransferStarted();
        await AskForCapabilitiesAsync().ConfigureAwait(false);
        IReadOnlySet<string> capabilities = await ReadCapabilitiesAsync().ConfigureAwait(false);
        bool isUpload = context.Upload is not null || context.PostData is not null;
        string command = isUpload ? Put : Get;
        if (!capabilities.Contains(command))
        {
            throw new HelperProtocolException(CurlExitCode.UnsupportedProtocol, $"{helperName} does not offer the {command} capability");
        }

        await SendCommandAsync($"{command} {context.Url.OriginalString}").ConfigureAwait(false);
        await ReadReplyAsync().ConfigureAwait(false);
        long bytes = await CopyBodyAsync().ConfigureAwait(false);
        int exitStatus = await helper.WaitForExitAsync(context.CancellationToken).ConfigureAwait(false);
        return exitStatus == 0
            ? TransferResult.Success(bytes)
            : TransferResult.Failure(CurlExitCode.RecvError, $"{helperName} exited with status {exitStatus}", bytes);
    }

    // A helper may answer and end without reading even this line, which breaks the pipe (off Windows, at once). What it
    // wrote is still there to read, and the command write meets the same broken pipe and reports its error (EXT-263).
    private async ValueTask AskForCapabilitiesAsync()
    {
        try
        {
            await WriteLineAsync("capabilities").ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
    }

    private async ValueTask<IReadOnlySet<string>> ReadCapabilitiesAsync()
    {
        HashSet<string> capabilities = new(StringComparer.Ordinal);
        while (true)
        {
            string line = await ReadLineAsync().ConfigureAwait(false) ?? await FailEndedCapabilitiesAsync().ConfigureAwait(false);
            if (line.Length == 0)
            {
                break;
            }

            // "Capabilities": a capability starting with '*' is mandatory, so one Curl does not know ends the transfer.
            string capability = line.TrimStart('*');
            if (line.StartsWith('*') && capability is not (Get or Put))
            {
                throw new HelperProtocolException(CurlExitCode.UnsupportedProtocol, $"{helperName} requires the unknown capability {capability}");
            }

            capabilities.Add(capability);
        }

        return capabilities;
    }

    // The output ended before the empty line that ends the capabilities: a crash, not a helper lacking a capability.
    private async ValueTask<string> FailEndedCapabilitiesAsync()
    {
        int exitStatus = await helper.WaitForExitAsync(context.CancellationToken).ConfigureAwait(false);
        throw exitStatus == 0
            ? Weird("closed its output before ending its capabilities")
            : new HelperProtocolException(CurlExitCode.RecvError, $"{helperName} exited with status {exitStatus}");
    }
    // Sends the command and the upload, then closes the helper's input. A helper may answer and end without reading them
    // all, which breaks the pipe: its own error then says why, so that is what the transfer reports (EXT-263).
    private async ValueTask SendCommandAsync(string command)
    {
        if (await WriteCommandAsync(command).ConfigureAwait(false) is { } broken)
        {
            FailOnErrorReply(await ReadLineAsync().ConfigureAwait(false) ?? string.Empty);
            throw broken;
        }
    }

    private async ValueTask<IOException?> WriteCommandAsync(string command) =>
        await BrokenPipeOfAsync(() => WriteLineAsync(command)).ConfigureAwait(false)
        ?? await WriteUploadAsync().ConfigureAwait(false)
        ?? await BrokenPipeOfAsync(() => helper.Input.DisposeAsync()).ConfigureAwait(false);

    private static async ValueTask<IOException?> BrokenPipeOfAsync(Func<ValueTask> write)
    {
        try
        {
            await write().ConfigureAwait(false);
            return null;
        }
        catch (IOException broken)
        {
            return broken;
        }
    }

    private async ValueTask ReadReplyAsync()
    {
        string reply = await ReadLineAsync().ConfigureAwait(false) ?? throw Weird("closed its output without a reply");
        FailOnErrorReply(reply);
        if (reply != "ok")
        {
            throw Weird($"replied \"{reply}\"; expected ok or error");
        }
    }

    private void FailOnErrorReply(string reply)
    {
        if (reply == ErrorReply || reply.StartsWith(ErrorReply + " ", StringComparison.Ordinal))
        {
            string message = reply.Length > ErrorReply.Length ? reply[(ErrorReply.Length + 1)..] : "error";
            throw new HelperProtocolException(CurlExitCode.RecvError, $"{helperName}: {message}");
        }
    }

    // Gives the broken pipe, if any. An upload that cannot be read is not one: its exception goes through with the helper's input
    // left open, so the helper is ended rather than told that what it has is all there is (ADR-2004).
    private async ValueTask<IOException?> WriteUploadAsync()
    {
        if (context.Upload is not { } upload)
        {
            return context.PostData is { } data ? await WriteToHelperAsync(data).ConfigureAwait(false) : null;
        }

        byte[] piece = new byte[81920];
        IOException? broken = null;
        int read;
        while (broken is null && (read = await upload.ReadAsync(piece, context.CancellationToken).ConfigureAwait(false)) > 0)
        {
            broken = await WriteToHelperAsync(piece.AsMemory(0, read)).ConfigureAwait(false);
        }

        return broken;
    }

    private ValueTask<IOException?> WriteToHelperAsync(ReadOnlyMemory<byte> bytes) =>
        BrokenPipeOfAsync(() => helper.Input.WriteAsync(bytes, context.CancellationToken));

    private async ValueTask<long> CopyBodyAsync()
    {
        byte[] buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await helper.Output.ReadAsync(buffer, context.CancellationToken).ConfigureAwait(false)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), context.CancellationToken).ConfigureAwait(false);
            total += read;
            context.Progress.ReportDownloaded(total, null);
        }

        return total;
    }

    private async ValueTask WriteLineAsync(string line)
    {
        await helper.Input.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), context.CancellationToken).ConfigureAwait(false);
        await helper.Input.FlushAsync(context.CancellationToken).ConfigureAwait(false);
    }

    // A line ends at LF; a CR before it is dropped, as a Windows batch file's echo ends lines with CRLF.
    // Read a byte at a time, so the body after the reply line stays in the pipe for CopyBodyAsync.
    private async ValueTask<string?> ReadLineAsync()
    {
        List<byte> line = [];
        byte[] one = new byte[1];
        while (await helper.Output.ReadAsync(one, context.CancellationToken).ConfigureAwait(false) == 1 && one[0] != (byte)'\n')
        {
            line.Add(one[0]);
            if (line.Count > MaximumLineLength)
            {
                throw Weird($"sent a line longer than {MaximumLineLength} bytes");
            }
        }

        return line.Count == 0 && one[0] != (byte)'\n' ? null : Encoding.UTF8.GetString([.. line]).TrimEnd('\r');
    }

    private HelperProtocolException Weird(string what) => new(CurlExitCode.WeirdServerReply, $"{helperName} {what}");
}
