namespace Curl.Engine;

/// <summary>
/// What <c>--engine list</c> prints in a curl that has no crypto engines, as ADR-0151 decides: Curl has
/// no OpenSSL to load an engine into, so it lists none. What a named engine does is the TLS connection's
/// (<c>OpenSslEngineLoad</c>).
/// </summary>
/// <remarks>
/// Measured 2026-09-28 (ADR-0151): <c>curl --engine list</c> prints
/// <c>Build-time engines:</c> and <c>  &lt;none&gt;</c> on the Schannel build.
/// </remarks>
internal static class NoCryptoEngines
{
    /// <summary>The lines <c>--engine list</c> prints on standard output: no build-time engines.</summary>
    internal static IReadOnlyList<string> ListLines { get; } = ["Build-time engines:", "  <none>"];
}
