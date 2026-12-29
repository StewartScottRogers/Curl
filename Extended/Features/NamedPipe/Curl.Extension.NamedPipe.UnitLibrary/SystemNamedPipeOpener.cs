using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;

namespace Curl.Extension.NamedPipe;

/// <summary>Opens a named pipe with <see cref="NamedPipeClientStream" />, failing at once when it is not there.</summary>
public sealed class SystemNamedPipeOpener : INamedPipeOpener
{
    /// <inheritdoc />
    // Excluded per ADR-0083: every line needs a live pipe, which only a server process can offer.
    [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin named pipe adapter; every line needs a live pipe.")]
    public async ValueTask<Stream> OpenAsync(NamedPipeName name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        NamedPipeClientStream pipe = new(name.ServerName, name.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            // No wait for a pipe that is not there, as --unix-socket fails at once on a missing socket (ADR-1021).
            await pipe.ConnectAsync(0, cancellationToken).ConfigureAwait(false);
            return pipe;
        }
        catch (TimeoutException) when (IsMissingLocalPipe(name, File.Exists))
        {
            // With no wait, .NET reports a missing pipe as a timeout; say what is wrong instead.
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw new FileNotFoundException("The named pipe was not found");
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Says whether a connect that timed out means the pipe is not there: only this computer's pipes can be looked for,
    /// and one that exists is busy, not missing.
    /// </summary>
    /// <param name="name">The pipe connected to.</param>
    /// <param name="pipeExists">Says whether a pipe's path exists.</param>
    /// <returns><see langword="true" /> for a pipe on this computer that does not exist.</returns>
    internal static bool IsMissingLocalPipe(NamedPipeName name, Func<string, bool> pipeExists) =>
        name.ServerName == "." && !pipeExists(name.ToString());
}
