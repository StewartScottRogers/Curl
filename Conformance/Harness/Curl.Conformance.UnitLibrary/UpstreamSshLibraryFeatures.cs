namespace Curl.Conformance;

/// <summary>
/// The SSH library feature every platform reports (BL-6285): <c>runtests.pl</c> derives <c>libssh2</c> from the SSH library
/// on curl's <c>-V</c> line, which every reference build links, and Curl's own SSH client stands in for it, as
/// <c>sftp</c> and <c>scp</c> are served on every platform. The reference builds link no libssh with a known bug, so
/// <c>badlibssh</c> is never reported.
/// </summary>
internal static class UpstreamSshLibraryFeatures
{
    public static readonly string[] Names =
    [
        "libssh2",
    ];
}
