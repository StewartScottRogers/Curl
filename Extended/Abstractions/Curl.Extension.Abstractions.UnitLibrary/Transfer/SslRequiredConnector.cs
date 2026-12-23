using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions;

/// <summary>
/// Opens one transfer's connections for an extension whose endpoint may or may not be TLS (ADR-1752): under
/// <c>--ssl-reqd</c> a connection without TLS fails with exit 64 before it is opened, so no hop, redirect and
/// token request included, goes out in clear text.
/// </summary>
/// <param name="inner">Opens the connections that are allowed.</param>
/// <param name="context">The transfer, whose <see cref="ITransferContext.SslLevel"/> decides.</param>
public sealed class SslRequiredConnector(IConnector inner, ITransferContext context) : IConnector
{
    /// <inheritdoc />
    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return context.SslLevel == TransportSecurityLevel.Required && !target.UseTls
            ? ValueTask.FromResult(ConnectResult.Failed(
                CurlExitCode.UseSslFailed, $"Requested SSL level failed: {target.Host}:{target.Port} is not TLS, which --ssl-reqd requires"))
            : inner.ConnectAsync(target, cancellationToken);
    }
}
