using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Looks up the trusted certificates of one name (<see cref="TrustedCertificates" />, ADR-1782).
/// </summary>
internal sealed partial class ServerCertificateVerification
{
    private static readonly StoreLocation[] StoreLocations = [StoreLocation.CurrentUser, StoreLocation.LocalMachine];

    /// <summary>Reads the system's roots, which .NET's chain engine otherwise reads by itself. A test seam.</summary>
    internal Func<IEnumerable<X509Certificate2>> ReadSystemRoots { get; init; } = () => StoreLocations.SelectMany(RootsOf);

    /// <summary>Gives the trusted certificates with the subject <paramref name="subjectName" />.</summary>
    /// <param name="subjectName">The DER encoding of the subject name.</param>
    /// <returns>Their DER encodings; none under <c>-k</c> and none when the <c>--cacert</c> file is unusable.</returns>
    internal IReadOnlyList<ReadOnlyMemory<byte>> TrustedCertificatesNamed(ReadOnlyMemory<byte> subjectName)
    {
        if (options.Insecure)
        {
            return [];
        }

        try
        {
            return
            [
                .. TrustedAnchors()
                    .Where(certificate => certificate.SubjectName.RawData.AsSpan().SequenceEqual(subjectName.Span))
                    .Select(certificate => new ReadOnlyMemory<byte>(certificate.RawData)),
            ];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return [];
        }
    }

    private IEnumerable<X509Certificate2> TrustedAnchors()
    {
        var (chainPolicy, anchorsBesideSystemStore) = ReadChainAnchors();
        return HasCaCertificates ? chainPolicy!.CustomTrustStore : anchorsBesideSystemStore.Concat(ReadSystemRoots());
    }

    private static X509Certificate2Collection RootsOf(StoreLocation location)
    {
        using var store = new X509Store(StoreName.Root, location, OpenFlags.ReadOnly);
        return store.Certificates;
    }
}
