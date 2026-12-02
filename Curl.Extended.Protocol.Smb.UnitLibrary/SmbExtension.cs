using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>The <c>smb://</c> and <c>smbs://</c> extension's description and handler factory (ADR-1528 decision 2).</summary>
public static class SmbExtension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "smb",
        "Downloads and uploads a file on an SMB share with smb://host/share/path (smbs:// is the same scheme curl 8.22.0 spoke over its SMB client): login over NTLM, SMBv1 (NT LM 0.12). curl 8.23.0 dropped SMB, so Curl keeps it as an extension; CURL_EXTENSIONS=0 switches it off.",
        ["smb", "smbs"],
        [],
        new Uri("https://learn.microsoft.com/openspecs/windows_protocols/ms-smb/f210069c-7086-4dc2-885e-861d9e7f2d19"));

    /// <summary>Creates the handler over curl's connector.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new SmbProtocolHandler(services.Connector);
    }
}
