namespace Curl.Conformance;

/// <summary>
/// A perl-script interpretation read a file or folder of upstream's source tree that the tree does not hold, so the
/// case cannot be judged (it is skipped, GF-0125) rather than failed.
/// </summary>
/// <param name="message">What the missing file or folder is, as the file system named it.</param>
/// <param name="innerException">The file system's own exception.</param>
internal sealed class UpstreamSourceFileMissingException(string message, Exception innerException) : Exception(message, innerException)
{
}
