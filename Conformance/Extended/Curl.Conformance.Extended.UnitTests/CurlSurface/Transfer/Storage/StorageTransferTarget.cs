using System.Security.Cryptography.X509Certificates;
using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Storage;

/// <summary>One storage scheme as the transfer checks see it: the reference server holding one object, the URL of that object and of one that is missing.</summary>
/// <param name="Host">The host curl connects to over TLS on port 443.</param>
/// <param name="ObjectUrl">The URL of the object <paramref name="CreateServer" /> holds.</param>
/// <param name="MissingUrl">A URL the server answers with an HTTP error status.</param>
/// <param name="RemoteName">The file name <c>-O</c> takes from <paramref name="ObjectUrl" />.</param>
/// <param name="Body">The object's bytes.</param>
/// <param name="Credentials">The options that authorize the transfer, if the scheme needs any.</param>
/// <param name="CreateServer">Makes a reference server that holds the object.</param>
/// <param name="PlainHttp">Whether the scheme reaches its service in plain HTTP on port 80 (<c>abfs</c>, ADR-1591) rather than over TLS on 443.</param>
internal sealed record StorageTransferTarget(
    string Host,
    string ObjectUrl,
    string MissingUrl,
    string RemoteName,
    byte[] Body,
    IReadOnlyList<string> Credentials,
    Func<IReferenceServer> CreateServer,
    bool PlainHttp = false)
{
    /// <summary>The port a TLS storage scheme reaches its service on: HTTPS.</summary>
    public const int Port = 443;

    /// <summary>The port a plain-HTTP storage scheme reaches its service on.</summary>
    public const int PlainPort = 80;

    /// <summary>Gets the port curl connects to: <see cref="PlainPort" /> for a plain-HTTP scheme, else <see cref="Port" />.</summary>
    public int ServicePort => PlainHttp ? PlainPort : Port;

    /// <summary>
    /// The self-signed certificate every check's server presents for <paramref name="Host" />. One per
    /// target, not one per run: .NET caches a TLS credential per certificate, and shrinking that cache
    /// as it fills can throw <see cref="ObjectDisposedException" /> inside a handshake (BL-6070).
    /// </summary>
    public X509Certificate2 Certificate { get; } = ReferenceCertificate.CreateSelfSigned(Host);
}
