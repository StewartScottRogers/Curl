using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.SshJump;

/// <summary>
/// How the jump host's key is checked (ADR-1619): <c>--knownhosts</c> names the file, <c>-k</c> skips the check as
/// it does for SFTP and SCP, and <c>--hostpubsha256</c> pins the jump host unless the target is itself an SFTP or
/// SCP server, whose own session then keeps that pin.
/// </summary>
/// <param name="KnownHostsFile">The <c>--knownhosts</c> file, or <see langword="null" /> for <c>.ssh/known_hosts</c> under the home directory.</param>
/// <param name="HostPublicKeySha256">The <c>--hostpubsha256</c> value, or <see langword="null" />.</param>
/// <param name="Insecure"><see langword="true" /> under <c>-k</c>: the known-hosts check is skipped.</param>
internal sealed record SshJumpHostKeyTrust(string? KnownHostsFile = null, string? HostPublicKeySha256 = null, bool Insecure = false)
{
    /// <summary>Gives the trust the option group's SSH and TLS trust settings describe.</summary>
    /// <param name="values">The option group's extension options.</param>
    /// <returns>The trust.</returns>
    internal static SshJumpHostKeyTrust Of(ExtensionOptionValues values) =>
        new(values.SshTrust.KnownHostsFile, values.SshTrust.HostPublicKeySha256, values.TlsTrust.Insecure);

    /// <summary>Gives the SSH options the session to the jump host checks its key with.</summary>
    /// <param name="target">The host and port the channel is opened to.</param>
    /// <param name="defaultKnownHostsPath">The known-hosts file used when <c>--knownhosts</c> is not given.</param>
    /// <returns>The options; no known-hosts path under <c>-k</c>.</returns>
    internal SshOptions OptionsFor(ConnectTarget target, string defaultKnownHostsPath) =>
        new()
        {
            KnownHostsPath = Insecure ? null : KnownHostsFile ?? defaultKnownHostsPath,
            HostPublicKeySha256 = IsSshTarget(target) ? null : HostPublicKeySha256,
        };

    private static bool IsSshTarget(ConnectTarget target) =>
        string.Equals(target.PoolScheme, "sftp", StringComparison.OrdinalIgnoreCase) || string.Equals(target.PoolScheme, "scp", StringComparison.OrdinalIgnoreCase);
}
