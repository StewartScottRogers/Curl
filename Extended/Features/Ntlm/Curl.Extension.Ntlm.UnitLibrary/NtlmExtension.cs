using Curl.Extension.Abstractions.Description;

namespace Curl.Extension.Ntlm;

/// <summary>
/// The NTLM extension (ADR-1644): <c>--ntlm</c> and <c>--proxy-ntlm</c>, and their <c>--no-</c> forms, work by default, though curl 8.24.0
/// dropped NTLM and refuses them (ADR-1641). The options keep curl's own names, so they are no <see cref="Curl.Extension.Abstractions.ExtensionOption" />;
/// the command line and the curl tool read the extension's state from <c>Curl.Extension.Composition</c>'s <c>ExtensionSwitch</c>,
/// and the exchange itself is the hand-built one in <c>Curl.Ntlm</c> and the HTTP handler, which this library does not reference.
/// <c>--anyauth</c> and <c>--proxy-anyauth</c> still never pick NTLM, <c>curl -V</c> lists no <c>NTLM</c>, and <c>Libcurl</c> has none.
/// </summary>
public static class NtlmExtension
{
    /// <summary>The long names of curl's options this extension keeps working, without the leading dashes.</summary>
    public static IReadOnlyList<string> OptionNames { get; } = ["ntlm", "proxy-ntlm"];

    /// <summary>Gets what <c>curl --extended-help</c> says about the extension.</summary>
    public static ExtensionDescription Description { get; } = new(
        "ntlm",
        "Keeps curl's --ntlm and --proxy-ntlm (and --no-proxy-ntlm) working, as an HTTP 401 or a proxy 407 answered with NTLM Type 1, then Type 3 on the same connection, though curl 8.24.0 dropped NTLM and refuses them. --anyauth and --proxy-anyauth still never pick NTLM.",
        [],
        [],
        new Uri("https://learn.microsoft.com/openspecs/windows_protocols/ms-nlmp/b38c36ed-2804-4868-a9ff-8dd3182128e4"));
}
