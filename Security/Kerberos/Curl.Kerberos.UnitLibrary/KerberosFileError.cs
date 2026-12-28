namespace Curl.Kerberos;

/// <summary>Why a credential cache or keytab could not be read, or a credential cache could not be written.</summary>
public enum KerberosFileError
{
    /// <summary>The file ends inside a field, or a length runs past its end.</summary>
    Truncated,

    /// <summary>
    /// The file does not start with the version this library reads: <c>0x05 0x04</c> for a
    /// credential cache, <c>0x05 0x02</c> for a keytab.
    /// </summary>
    UnknownVersion,

    /// <summary>The file named by the cache or keytab name does not exist.</summary>
    NotFound,

    /// <summary>
    /// The name's type prefix is one this library does not support: anything but
    /// <c>FILE:</c>, <c>DIR:</c>, <c>KCM:</c> or, with an <see cref="IKerberosKeyring" /> given,
    /// <c>KEYRING:</c> for reading a credential cache, <c>FILE:</c>, <c>DIR:</c> or <c>KCM:</c>
    /// for storing a credential in one, and anything
    /// but <c>FILE:</c> or <c>WRFILE:</c> for a keytab.
    /// </summary>
    UnsupportedType,

    /// <summary>
    /// A <c>DIR:</c> collection's <c>primary</c> file does not start with a line ending in a
    /// newline that names a file starting <c>tkt</c> with no <c>/</c> in it, as MIT's
    /// <c>cc_dir.c</c> requires (<c>KRB5_CC_FORMAT</c>).
    /// </summary>
    DirectoryPrimaryMalformed,

    /// <summary>
    /// No KCM daemon listens on the configured socket, or <c>[libdefaults] kcm_socket</c> is
    /// <c>-</c>, which turns the Unix socket off.
    /// </summary>
    KcmNotRunning,

    /// <summary>
    /// The KCM daemon answered a request with a non-zero status;
    /// <see cref="KerberosFileException.KcmStatus" /> holds it.
    /// </summary>
    KcmFailed,

    /// <summary>
    /// A KCM reply is shorter than its status code, longer than MIT's 10 MiB limit, or not
    /// shaped as its request's reply must be.
    /// </summary>
    KcmReplyMalformed,

    /// <summary>
    /// A <c>krb5.conf</c> <c>default_ccache_name</c> or <c>default_keytab_name</c> holds a
    /// <c>%{</c> with no closing <c>}</c>, or a <c>%{token}</c> MIT's parameter expansion
    /// does not know (MIT's <c>EINVAL</c>).
    /// </summary>
    PathTokenInvalid,

    /// <summary>
    /// A credential cannot be stored in the cache: the <see cref="CredentialCacheStore" /> was
    /// given no <see cref="IKerberosFileWriter" />.
    /// </summary>
    NotWritable,

    /// <summary>
    /// A <c>KEYRING:</c> cache name names an anchor MIT's <c>cc_keyring.c</c> does not know (not
    /// <c>process</c>, <c>thread</c>, <c>session</c>, <c>user</c>, <c>persistent</c> or <c>legacy</c>;
    /// MIT's <c>KRB5_KCC_INVALID_ANCHOR</c>), or a <c>persistent</c> anchor's collection is not a
    /// user id or names a user with no persistent keyring (<c>KRB5_KCC_INVALID_UID</c>).
    /// </summary>
    KeyringNameInvalid,

    /// <summary>
    /// A <c>KEYRING:</c> collection's <c>krb_ccache:primary</c> key is shorter than its eight-byte
    /// header, its name runs past its end, or its version is not 1, which MIT's
    /// <c>cc_keyring.c</c> refuses (<c>KRB5_CC_END</c>, <c>KRB5_KCC_UNKNOWN_VERSION</c>).
    /// </summary>
    KeyringPrimaryMalformed,

    /// <summary>
    /// A credential cache file ends before its default principal does, after a whole header
    /// (MIT's <c>KRB5_CC_END</c>).
    /// </summary>
    EndOfCache,

    /// <summary>The user may not read the credential cache file (MIT's <c>KRB5_FCC_PERM</c>).</summary>
    AccessDenied,
}
