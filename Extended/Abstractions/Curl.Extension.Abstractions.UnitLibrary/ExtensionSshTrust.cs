namespace Curl.Extension.Abstractions;

/// <summary>
/// The transfer's own SSH host key settings, for an extension that opens an SSH session of its own (the
/// <c>--ssh-jump</c> jump host, ADR-1618) and checks that host's key as curl's SFTP and SCP check theirs.
/// <c>-k</c> is <see cref="ExtensionTlsTrust.Insecure" />, which turns the SSH key check off as well.
/// </summary>
/// <param name="KnownHostsFile">The <c>--knownhosts</c> file, or <see langword="null" /> for <c>.ssh/known_hosts</c> under the home directory.</param>
/// <param name="HostPublicKeySha256">The <c>--hostpubsha256</c> value, base64, or <see langword="null" />.</param>
public sealed record ExtensionSshTrust(string? KnownHostsFile = null, string? HostPublicKeySha256 = null);
