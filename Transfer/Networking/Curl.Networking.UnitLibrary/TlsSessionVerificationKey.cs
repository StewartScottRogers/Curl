using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Names every setting that decides whether a handshake accepts the server, or which client certificate it sends,
/// as one text, so a TLS session is resumed only under the settings it was made with (STD-591, ADR-1801). A resumed
/// handshake carries no certificate and no signature, so a check that is new or stricter since the session was made
/// would otherwise never run. <see cref="TlsSessionCache.PeerKey" /> and <see cref="SslStreamSessionPartitions" />
/// tell sessions apart by it.
/// </summary>
/// <remarks>
/// A file is named by its path and by its contents, so replacing the <c>--crlfile</c> or <c>--cacert</c> file in place
/// ends the sessions made under the old one. A CA, revocation list or pinned key file whose contents cannot be read a
/// second time, such as a pipe, gives a text no other call gives: such a session is never resumed.
/// </remarks>
internal static class TlsSessionVerificationKey
{
    private const string Unread = "UNREAD";

    /// <summary>
    /// Names the server a session belongs to: curl's <c>scheme:host:port</c>, then the name its certificate is checked
    /// against where that is another, and the proxies or Unix domain socket it is reached through (ADR-1877).
    /// </summary>
    /// <param name="targetHost">The host name the server certificate is checked against.</param>
    /// <param name="peer">The server the connection was opened for and its route there.</param>
    /// <returns>The name, equal for two connections only when they reach the same server the same way.</returns>
    internal static string NameOf(string targetHost, TlsSessionPeer peer) => string.Concat(
        [
            string.Create(CultureInfo.InvariantCulture, $"{peer.Scheme}:{peer.Host.ToLowerInvariant()}:{peer.Port}"),
            Text("NAME", string.Equals(targetHost, peer.Host, StringComparison.OrdinalIgnoreCase) ? null : targetHost.ToLowerInvariant()),
            Text("VIA", peer.Route),
        ]);

    /// <summary>
    /// Names the server and every setting a session is told apart by: <see cref="NameOf" />, under <c>-k</c> the host and
    /// port dialled in place of the server's own, which curl names only then too, and <see cref="Of(TlsClientOptions)" />.
    /// </summary>
    /// <param name="targetHost">The host name the server certificate is checked against.</param>
    /// <param name="peer">The server the connection was opened for and its route there.</param>
    /// <param name="options">The handshake's TLS options, <see cref="TlsClientOptions.CaCertificateFile" /> naming the CA file in force.</param>
    /// <returns>The text, equal for two handshakes only when one may resume the other's session.</returns>
    internal static string Of(string targetHost, TlsSessionPeer peer, TlsClientOptions options) =>
        NameOf(targetHost, peer) + Text("CHOST", options.Insecure ? peer.DialledInstead : null) + Of(options);

    /// <summary>
    /// Returns the settings' text: for each setting given, <c>:</c>, its label (curl's <c>Curl_ssl_peer_key_make</c>
    /// label where it has one) and its value, an option's text as the SHA-256 of it; empty for the default settings.
    /// </summary>
    /// <param name="options">The handshake's TLS options, <see cref="TlsClientOptions.CaCertificateFile" /> naming the CA file in force.</param>
    /// <returns>The text, equal for two handshakes only when they check the server alike.</returns>
    internal static string Of(TlsClientOptions options) => string.Concat(
        [
            Flag("NO-VRFY-PEER", options.Insecure),
            Flag("NO-VRFY-HOST", options.Insecure && !options.ChecksHostNameWhenInsecure),
            Flag("VRFY-STATUS", options.RequireCertificateStatus),
            Versions(options.MinimumVersion, options.MaximumVersion),
            Flag("NATIVE-CA", options.UsesNativeCaStore),
            Flag("NO-REVOKE", options.SkipRevocationCheck),
            Flag("REVOKE-BEST-EFFORT", options.RevocationCheckBestEffort),
            Text("CIPHER", options.Ciphers),
            Text("CIPHER13", options.Tls13Ciphers),
            Text("CURVES", options.Curves),
            Text("SIGALGS", options.SignatureAlgorithms),
            Text("OPENSSL-CONF", options.SystemPolicy.Text),
            TrustFile("CA", options.CaCertificateFile),
            Blob("CABLOB", options.CaCertificateBlob),
            Directories("CAPATH", options.CaCertificateDirectory),
            TrustFile("CRL", options.CertificateRevocationListFile),
            PinnedKey(options.PinnedPublicKey),
            ClientCertificatePart(options),
        ]);

    /// <summary>
    /// The client certificate's part, whose <c>:CCERT-</c>, <c>:KEY-</c>, <c>:CT-</c> and <c>:KT-</c> labels are curl
    /// 8.22.0's <c>cf_ssl_peer_key_add_mtls</c>'s; the types are upper-cased, and the pass phrase is never part of it
    /// (upstream test3304).
    /// </summary>
    private static string ClientCertificatePart(TlsClientOptions options) =>
        PathOf("CCERT", options.ClientCertificate)
        + ClientCertificateContents(options.ClientCertificate)
        + PathOf("KEY", options.PrivateKey)
        + TypeOf("CT", options.CertificateType)
        + TypeOf("KT", options.PrivateKeyType)
        + Blob("CCERTBLOB", options.ClientCertificateBlob)
        + Blob("KEYBLOB", options.PrivateKeyBlob)
        + Flag("AUTO-CCERT", options.AutoClientCertificate);

    // A certificate store path is no file, and names its certificate by thumbprint.
    private static string ClientCertificateContents(string? path) =>
        string.IsNullOrEmpty(path) ? string.Empty
            : $":CCERT-SHA256-{(PathAsGivenFiles.ForProcess.FileExists(path) ? DigestOrNeverTheSame(path) : Unread)}";

    private static string Versions(TlsVersion minimum, TlsVersion maximum) =>
        minimum == TlsVersion.SystemDefault && maximum == TlsVersion.SystemDefault ? string.Empty : $":TLSVER-{minimum}-{maximum}";

    private static string Flag(string label, bool given) => given ? $":{label}" : string.Empty;

    // An option's text is written as its digest, so no value can read as another option's part.
    private static string Text(string label, string? value) =>
        value is null ? string.Empty : $":{label}-{Digest(Encoding.UTF8.GetBytes(value))}";

    private static string Blob(string label, ReadOnlyMemory<byte>? contents) =>
        contents is { } bytes ? $":{label}-{Digest(bytes.Span)}" : string.Empty;

    private static string PathOf(string label, string? path) =>
        string.IsNullOrEmpty(path) ? string.Empty : $":{label}-{Path.GetFullPath(path)}";

    private static string TypeOf(string label, string? type) =>
        string.IsNullOrEmpty(type) ? string.Empty : $":{label}-{type.ToUpperInvariant()}";

    private static string TrustFile(string label, string? path) =>
        string.IsNullOrEmpty(path) ? string.Empty : $"{PathOf(label, path)}:{label}-SHA256-{DigestOrNeverTheSame(path)}";

    private static string PinnedKey(string? pinnedPublicKey) =>
        pinnedPublicKey is null || pinnedPublicKey.StartsWith(PinnedPublicKey.HashPrefix, StringComparison.Ordinal)
            ? Text("PINNED", pinnedPublicKey)
            : $"{Text("PINNED", pinnedPublicKey)}:PINNED-SHA256-{DigestOrNeverTheSame(pinnedPublicKey)}";

    // Contents that cannot be compared are taken as changed.
    private static string DigestOrNeverTheSame(string path) => ContentsDigest(path) ?? $"{Unread}-{Guid.NewGuid():N}";

    // The files OpenSSL's hashed directory lookup can read, <hash>.<n> and <hash>.r<n>, by name and contents. One that
    // cannot be read adds no trust, and gives another text once it can be.
    private static string Directories(string label, string? directories)
    {
        if (directories is null)
        {
            return string.Empty;
        }

        StringBuilder files = new();
        foreach (string directory in directories.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            files.Append(directory).Append('\n');
            foreach (string file in ServerCertificateVerification.ListFilesOrNothing(directory).Where(IsNamedByAHash).Order(StringComparer.Ordinal))
            {
                files.Append(Path.GetFileName(file)).Append(' ').Append(ContentsDigest(file) ?? Unread).Append('\n');
            }
        }

        return Text(label, files.ToString());
    }

    private static bool IsNamedByAHash(string file) => Path.GetExtension(file).Length > 1 && Path.GetFileNameWithoutExtension(file).Length == 8;

    // Null for a file that is missing, cannot be read or is empty, as a pipe is by its length and once it has been read:
    // opening a named pipe again would wait for a writer that never comes.
    private static string? ContentsDigest(string path)
    {
        try
        {
            if (LengthOf(path) == 0)
            {
                return null;
            }

            using FileStream contents = PathAsGivenFiles.ForProcess.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(contents));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    // The length of the file, or of the one a symbolic link leads to; making a link needs a right a unit test may not have.
    [ExcludeFromCodeCoverage]
    private static long LengthOf(string path)
    {
        FileInfo file = new(path);
        return (file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file).Length;
    }

    private static string Digest(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
