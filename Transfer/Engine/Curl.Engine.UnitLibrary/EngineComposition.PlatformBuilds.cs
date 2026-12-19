using Curl.Original.Protocol.Ldap;
using Curl.Ssh.Negotiation;

namespace Curl.Engine;

internal static partial class EngineComposition
{
    /// <summary>
    /// Gives the LDAP library the platform's curl is built with: WinLDAP on Windows, OpenLDAP elsewhere.
    /// </summary>
    /// <param name="runsOnWindows">Whether the run is on Windows.</param>
    /// <returns>The dialect.</returns>
    internal static LdapDialect LdapDialectFor(bool runsOnWindows) =>
        runsOnWindows ? LdapDialect.WinLdap : LdapDialect.OpenLdap;

    /// <summary>
    /// Gives the SSH algorithms every platform's curl offers: the OpenSSL-backed libssh2 build's. The
    /// official curl 8.24.0 for Windows (<c>curl-8.24.0_1-win64-mingw</c>) links libssh2 against
    /// OpenSSL, as the Linux and macOS builds do, so Windows no longer offers the WinCNG list
    /// (BL-6889, STD-483).
    /// </summary>
    /// <returns>The algorithm preferences.</returns>
    internal static SshAlgorithmPreferences SshAlgorithmPreferencesFor() => SshAlgorithmPreferences.OpenSslReference;
}
