namespace Curl.Extension.Abstractions;

/// <summary>
/// The extension options one option group of a command line gave, which an extension reads at
/// transfer time: the value of each option given, or the empty string for a flag (ADR-1006).
/// </summary>
/// <param name="valuesByName">Each given option's value by its long name; the last one given wins.</param>
/// <param name="tlsTrust">The transfer's TLS trust settings; <see langword="null" /> for the system store with verification.</param>
/// <param name="connectionOverrides">The transfer's <c>--resolve</c> and <c>--connect-to</c> values; <see langword="null" /> for neither.</param>
/// <param name="clientCertificates">The transfer's TLS client certificates (<c>--cert</c>, <c>--proxy-cert</c>); <see langword="null" /> for none.</param>
/// <param name="sshTrust">The transfer's SSH host key settings (<c>--knownhosts</c>, <c>--hostpubsha256</c>); <see langword="null" /> for neither.</param>
public sealed class ExtensionOptionValues(IReadOnlyDictionary<string, string> valuesByName, ExtensionTlsTrust? tlsTrust = null, ExtensionConnectionOverrides? connectionOverrides = null, ExtensionClientCertificates? clientCertificates = null, ExtensionSshTrust? sshTrust = null)
{
    /// <summary>Gets the transfer's SSH host key settings (<c>--knownhosts</c>, <c>--hostpubsha256</c>).</summary>
    public ExtensionSshTrust SshTrust { get; } = sshTrust ?? new ExtensionSshTrust();

    /// <summary>Gets the transfer's TLS client certificates (<c>--cert</c>, <c>--key</c>, <c>--proxy-cert</c>).</summary>
    public ExtensionClientCertificates ClientCertificates { get; } = clientCertificates ?? new ExtensionClientCertificates();

    /// <summary>Gets the transfer's <c>--resolve</c> and <c>--connect-to</c> values.</summary>
    public ExtensionConnectionOverrides ConnectionOverrides { get; } = connectionOverrides ?? ExtensionConnectionOverrides.None;

    /// <summary>Gets the transfer's TLS trust settings (<c>--cacert</c>, <c>--capath</c>, <c>-k</c>).</summary>
    public ExtensionTlsTrust TlsTrust { get; } = tlsTrust ?? new ExtensionTlsTrust();

    /// <summary>Gets the values of a command line that gave no extension option.</summary>
    public static ExtensionOptionValues None { get; } = new(new Dictionary<string, string>());

    /// <summary>Reports whether the command line gave <paramref name="option" />.</summary>
    /// <param name="option">The extension's option.</param>
    /// <returns><see langword="true" /> when it was given.</returns>
    public bool IsGiven(ExtensionOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        return valuesByName.ContainsKey(option.Name);
    }

    /// <summary>Gives the value the command line gave <paramref name="option" />.</summary>
    /// <param name="option">The extension's option.</param>
    /// <returns>The value, the empty string for a flag, or <see langword="null" /> when it was not given.</returns>
    public string? ValueOf(ExtensionOption option)
    {
        ArgumentNullException.ThrowIfNull(option);
        return valuesByName.GetValueOrDefault(option.Name);
    }
}
