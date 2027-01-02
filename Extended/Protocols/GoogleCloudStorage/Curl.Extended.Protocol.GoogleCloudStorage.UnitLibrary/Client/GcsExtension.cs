using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>The <c>gs://</c> extension's description and handler factory (ADR-1099).</summary>
public static class GcsExtension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "gs",
        "Reads and writes Google Cloud Storage objects at gs://bucket/object (the host is the bucket, so a port is refused with exit 3; STORAGE_EMULATOR_HOST names another server) over the XML API: an object name downloads it, -T uploads it (a ?query other than ?acl, ?retention, ?compose, ?partNumber=N&uploadId=ID or ?upload_id=ID is refused with exit 4, since it could replace the object; a signed URL's parameters and ?userProject are sent), an empty name or one ending in / lists the names under it, one per line with control characters written \\xHH (a backslash that would read as such as \\x5C); --oauth2-bearer TOKEN sends an OAuth access token, --user ACCESS_ID:SECRET signs with an HMAC key (GOOG4-HMAC-SHA256), and STORAGE_EMULATOR_HOST names an emulator. A gs:// URL uses gs_proxy, else https_proxy or HTTPS_PROXY, else ALL_PROXY, as wss:// does (ADR-1297). With --ssl-reqd a plain-HTTP emulator is refused with exit 64.",
        ["gs"],
        [],
        new Uri("https://cloud.google.com/storage/docs/xml-api/overview"));

    /// <summary>
    /// Creates the handler over curl's connector, reading <c>STORAGE_EMULATOR_HOST</c> from the run's environment
    /// (<see cref="ProtocolHandlerServices.ReadEnvironmentVariable" />), else the process environment (BL-4534).
    /// </summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new GcsProtocolHandler(services.Connector, services.ReadEnvironmentVariable ?? Environment.GetEnvironmentVariable);
    }
}
