using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// Starts a helper through the process starter the host gave the extensions, so under <c>Curl.Api</c> the host's starter
/// runs it (EXT-169, ADR-1551). The helper's standard error is inherited, unless <c>--stderr</c> sends standard error
/// elsewhere: then it is piped and copied there until the helper's end.
/// </summary>
/// <param name="starter">The host's process starter.</param>
/// <param name="redirectedStandardError">Gives where <c>--stderr</c> sends standard error, or <see langword="null" /> without the option.</param>
internal sealed class ExtensionHelperProcessStarter(IExtensionProcessStarter starter, Func<Stream?>? redirectedStandardError = null) : IHelperProcessStarter
{
    /// <summary>The longest the rest of a killed helper's standard error is waited for: a program it left running holds the pipe open.</summary>
    internal static readonly TimeSpan StandardErrorDrainLimit = TimeSpan.FromSeconds(1);

    /// <inheritdoc />
    public IHelperProcess Start(string program, string url)
    {
        Stream? destination = redirectedStandardError?.Invoke();
        return destination is null
            ? new ExtensionHelperProcess(starter.Start(program, [url]), Task.CompletedTask)
            : Copying(starter.StartWithStandardErrorPiped(program, [url]), destination);
    }

    private static ExtensionHelperProcess Copying(IExtensionProcess process, Stream destination) =>
        new(process, process.StandardError is { } standardError ? CopyStandardErrorAsync(standardError, destination) : Task.CompletedTask);

    // Each piece is written and flushed as it comes, as an inherited standard error would be. A failed read or write
    // ends the copy and leaves the transfer as it was, as curl ignores a failed write to its standard error.
    private static async Task CopyStandardErrorAsync(Stream standardError, Stream destination)
    {
        var buffer = new byte[4096];
        try
        {
            int read;
            while ((read = await standardError.ReadAsync(buffer).ConfigureAwait(false)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
                await destination.FlushAsync().ConfigureAwait(false);
            }
        }
        catch (Exception failure) when (failure is IOException or ObjectDisposedException)
        {
        }
    }

    // Disposing kills the helper if it is still running, which ends a helper whose transfer was cancelled.
    private sealed class ExtensionHelperProcess(IExtensionProcess process, Task standardErrorCopy) : IHelperProcess
    {
        public Stream Input => process.StandardInput;

        public Stream Output => process.StandardOutput;

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => process.WaitForExitAsync(cancellationToken);

        public async ValueTask DisposeAsync()
        {
            process.Kill();
            try
            {
                await standardErrorCopy.WaitAsync(StandardErrorDrainLimit).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
            }

            process.Dispose();
        }
    }
}
