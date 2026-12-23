namespace Curl.Extended.Protocol.Smb;

/// <summary>Why <see cref="SmbOpenRequest" /> opens a file, which decides its access, sharing and disposition.</summary>
internal enum SmbOpenPurpose
{
    /// <summary>A download: the file must exist and is only read.</summary>
    Read,

    /// <summary>An upload that replaces the file: it is created or truncated.</summary>
    Overwrite,

    /// <summary>An upload under <c>-a</c> or <c>-C</c>: the file is created if missing and never truncated (ADR-1694).</summary>
    Append,
}
