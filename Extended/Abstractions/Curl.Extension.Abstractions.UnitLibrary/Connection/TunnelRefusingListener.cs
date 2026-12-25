namespace Curl.Extension.Abstractions.Connection;

/// <summary>
/// The listener of FTP's active mode (<c>-P</c>) under a connection hook that opens a tunnel (ADR-1829): it binds nothing. The
/// server is behind the tunnel, so it could reach a port on this machine only outside it, or not at all.
/// </summary>
/// <param name="option">The option that activated the hook, which the failure names.</param>
internal sealed class TunnelRefusingListener(ExtensionOption option) : IConnectionListener
{
    private readonly ListenResult _refusal = ListenResult.Failed(
        CurlExitCode.FtpPortFailed,
        $"--{option.Name} cannot be used with --ftp-port (-P): the server would have to connect back outside the tunnel");

    /// <inheritdoc />
    public ListenResult? RefusalBeforeListening => _refusal;

    /// <inheritdoc />
    public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(_refusal);
}
