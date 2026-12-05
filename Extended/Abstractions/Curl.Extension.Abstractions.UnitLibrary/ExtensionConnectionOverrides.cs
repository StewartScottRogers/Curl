namespace Curl.Extension.Abstractions;

/// <summary>
/// The transfer's own <c>--resolve</c> and <c>--connect-to</c> values, for an extension that opens connections of its
/// own (for example <c>--odoh-proxy</c>) and dials them as curl dials the transfer's: a <c>--resolve</c> entry pins a
/// host and port to an address, a <c>--connect-to</c> mapping sends a host and port to another.
/// </summary>
/// <param name="ResolveEntries">The <c>--resolve</c> values, verbatim, in the order given.</param>
/// <param name="ConnectToMappings">The <c>--connect-to</c> values, verbatim, in the order given.</param>
public sealed record ExtensionConnectionOverrides(IReadOnlyList<string> ResolveEntries, IReadOnlyList<string> ConnectToMappings)
{
    /// <summary>Gets the overrides of a transfer with neither option.</summary>
    public static ExtensionConnectionOverrides None { get; } = new([], []);
}
