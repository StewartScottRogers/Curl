using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Wire;

/// <summary>A reply that ends the transfer, with the exit code the specification gives it (ADR-1999).</summary>
internal sealed class MemcachedReplyException(CurlExitCode exitCode, string message) : Exception(message)
{
    /// <summary>The exit code the transfer ends with.</summary>
    internal CurlExitCode ExitCode { get; } = exitCode;
}
