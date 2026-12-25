using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry.Client;

/// <summary>The <c>oci://</c> extension's description and handler factory (ADR-1093).</summary>
public static class OciRegistryExtension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "oci",
        "Pulls from and pushes to an OCI or Docker registry over HTTPS: oci://registry[:port]/name[:tag] writes the manifest (tag latest when none is given), oci://registry[:port]/name@digest writes the blob; a 401 is answered with the registry's Bearer token, anonymous or for --user, and a redirect (a blob's to storage) is followed within --max-redirs and --proto-redir, whose default allows http, with the token only on the registry's own origin. With -T it pushes instead: to name@digest as a blob through a monolithic upload session (skipped when the registry has it), to name[:tag] as a manifest with its mediaType. An upload answered 307 or 308 is sent again, body and all, to the Location. An oci:// URL uses oci_proxy, else https_proxy or HTTPS_PROXY, else ALL_PROXY, as wss:// does (ADR-1297). It transfers only whole manifests and blobs, so -r and -C (other than offset 0) fail with exit 4. With --ssl-reqd an http:// token realm, redirect or upload location ends the transfer with exit 64.",
        ["oci"],
        [],
        new Uri("https://github.com/opencontainers/distribution-spec/blob/v1.1.0/spec.md"));

    /// <summary>Creates the handler over curl's connector.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new OciRegistryProtocolHandler(services.Connector);
    }
}
