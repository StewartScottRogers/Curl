using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// How <c>--engine &lt;name&gt;</c> fails a TLS connection in the OpenSSL build. Curl has no OpenSSL to load an engine
/// into, so every name fails as that build fails for one it cannot load (ADR-0151). curl 8.24.0 loads the engine only
/// once a connection is made and about to begin TLS, before it reads the ciphers, certificates or lists; a transfer
/// without TLS never loads it (measured on OpenSSL 3.5.10, BL-7532). The Schannel build ignores the name.
/// </summary>
internal static class OpenSslEngineLoad
{
    /// <summary>The error for <c>--engine dynamic</c>, exit 66.</summary>
    internal const string DynamicEngineFailedMessage = "Failed to initialize SSL Engine 'dynamic': error:00000000:lib(0)::reason(0)";

    /// <summary>The error for any engine name but <c>dynamic</c>, exit 53.</summary>
    internal const string EngineNotFoundMessage = "Failed to initialize provider: error:12800067:DSO support routines::could not load the shared library";

    /// <summary>Returns the failure a TLS handshake ends with before it starts.</summary>
    /// <param name="engine">The <c>--engine</c> name, or <see langword="null" /> when not given.</param>
    /// <param name="matchesSchannelBuild">Whether this is the Schannel build.</param>
    /// <returns>The exit code and message, or <see langword="null" /> to go on.</returns>
    internal static (CurlExitCode ExitCode, string Message)? Failure(string? engine, bool matchesSchannelBuild) => (engine, matchesSchannelBuild) switch
    {
        (null, _) or (_, true) => null,
        ("dynamic", _) => (CurlExitCode.SslEngineInitFailed, DynamicEngineFailedMessage),
        _ => (CurlExitCode.SslEngineNotFound, EngineNotFoundMessage),
    };
}
