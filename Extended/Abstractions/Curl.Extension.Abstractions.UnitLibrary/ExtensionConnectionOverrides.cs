namespace Curl.Extension.Abstractions;

/// <summary>
/// The transfer's own <c>--resolve</c>, <c>--connect-to</c> and <c>--preproxy</c> values, for an extension that opens
/// connections of its own (for example <c>--odoh-proxy</c>) and dials them as curl dials the transfer's: a <c>--resolve</c>
/// entry pins a host and port to an address, a <c>--connect-to</c> mapping sends a host and port to another, and a
/// pre-proxy is the SOCKS proxy the connector dials first on the way to an HTTP or HTTPS proxy.
/// </summary>
/// <param name="ResolveEntries">The <c>--resolve</c> values, verbatim, in the order given.</param>
/// <param name="ConnectToMappings">The <c>--connect-to</c> values, verbatim, in the order given.</param>
/// <param name="PreProxy">The <c>--preproxy</c> value, verbatim, or <see langword="null" /> when none was given.</param>
public sealed record ExtensionConnectionOverrides(IReadOnlyList<string> ResolveEntries, IReadOnlyList<string> ConnectToMappings, string? PreProxy = null)
{
    /// <summary>Gets the overrides of a transfer with none of the options.</summary>
    public static ExtensionConnectionOverrides None { get; } = new([], []);

    /// <summary>
    /// Gets the group's other options that choose the server a connection reaches, one <c>name=value</c> line each:
    /// <c>--unix-socket</c>, <c>--abstract-unix-socket</c>, <c>--doh-url</c>, <c>--dns-servers</c> and
    /// <c>--haproxy-clientip</c>.
    /// </summary>
    public IReadOnlyList<string> RoutingOptions { get; init; } = [];

    /// <summary>The <see cref="RoutingOptions"/> lines of the values given; an option not given has none.</summary>
    /// <param name="options">Each option's name and value, <see langword="null" /> when it was not given.</param>
    /// <returns>The lines.</returns>
    public static IReadOnlyList<string> RoutingOptionsOf(params (string Name, string? Value)[] options) =>
        [.. options.Where(option => option.Value is not null).Select(option => option.Name + "=" + option.Value)];
}
