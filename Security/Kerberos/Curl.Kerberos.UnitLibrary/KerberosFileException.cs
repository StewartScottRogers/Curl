using System.Globalization;

namespace Curl.Kerberos;

/// <summary>
/// Thrown when a credential cache or keytab cannot be read, or a credential cache cannot be
/// written. <see cref="Error" /> says why.
/// </summary>
public sealed class KerberosFileException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="KerberosFileException" /> class.
    /// </summary>
    /// <param name="error">Why the file could not be read or written.</param>
    public KerberosFileException(KerberosFileError error)
        : base($"Kerberos file could not be read or written: {error}.")
    {
        Error = error;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="KerberosFileException" /> class for a KCM
    /// daemon's refusal.
    /// </summary>
    /// <param name="error">Why the cache could not be read.</param>
    /// <param name="kcmStatus">The status code the KCM daemon answered with.</param>
    public KerberosFileException(KerberosFileError error, int kcmStatus)
        : base(string.Create(CultureInfo.InvariantCulture, $"Kerberos file could not be read or written: {error} (KCM status {kcmStatus})."))
    {
        Error = error;
        KcmStatus = kcmStatus;
    }

    /// <summary>Creates the failure to read the credential cache file at <paramref name="filePath" />.</summary>
    /// <param name="error">Why the read failed.</param>
    /// <param name="filePath">The file's path.</param>
    public KerberosFileException(KerberosFileError error, string filePath)
        : this(error)
    {
        FilePath = filePath;
    }

    /// <summary>Gets the credential cache file that could not be read; <see langword="null" /> when the failure names no file.</summary>
    public string? FilePath { get; }

    /// <summary>Gets why the file could not be read or written.</summary>
    public KerberosFileError Error { get; }

    /// <summary>Gets the KCM daemon's non-zero status code, or <see langword="null" /> when no KCM daemon refused anything.</summary>
    public int? KcmStatus { get; }
}
