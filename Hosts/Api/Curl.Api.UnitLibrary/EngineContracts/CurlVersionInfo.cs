namespace Curl.Api.EngineContracts;

/// <summary>
/// What <c>curl_version_info</c> reports about the engine (<c>curl_version_info_data</c>): the
/// version, the features, the protocols and the TLS backend (ADR-0509). Features are by name, as
/// <c>feature_names</c> lists them; <c>Libcurl</c> derives the <c>CURL_VERSION_*</c> bitmask.
/// Every default describes libcurl 8.22.0 with nothing built in; an engine fills in what it has.
/// </summary>
public sealed record CurlVersionInfo
{
    /// <summary><c>version</c>: the version text. Default <c>8.22.0</c>, the targeted libcurl.</summary>
    public string Version { get; init; } = "8.24.0";

    /// <summary><c>version_num</c>: the version as <c>0xXXYYZZ</c>. Default <c>0x081600</c> (8.22.0).</summary>
    public int VersionNumber { get; init; } = 0x081800;

    /// <summary><c>host</c>: the platform the engine was built for. Default empty.</summary>
    public string Host { get; init; } = "";

    /// <summary><c>feature_names</c>: the names of the features built in, such as <c>SSL</c> or <c>IPv6</c>. Default empty.</summary>
    public IReadOnlyList<string> Features { get; init; } = [];

    /// <summary><c>protocols</c>: the lower-case schemes supported, such as <c>http</c>. Default empty.</summary>
    public IReadOnlyList<string> Protocols { get; init; } = [];

    /// <summary><c>ssl_version</c>: the TLS backend's name and version, such as <c>Schannel</c>. Default <see langword="null"/> (no TLS).</summary>
    public string? TlsBackend { get; init; }

    /// <summary>The library tokens <c>curl_version</c> appends after <see cref="TlsBackend"/>, in order, such as <c>zlib/1.4</c> or <c>WinIDN</c>. Default empty.</summary>
    public IReadOnlyList<string> LibraryTokens { get; init; } = [];

    /// <summary><c>libz_version</c>: the zlib version, such as <c>1.4</c>. Default <see langword="null"/>.</summary>
    public string? LibzVersion { get; init; }

    /// <summary><c>brotli_version</c>: the brotli version, such as <c>1.2.1</c>. Default <see langword="null"/>.</summary>
    public string? BrotliVersion { get; init; }

    /// <summary><c>brotli_ver_num</c>: the brotli version as <c>0xXXYYYZZZ</c>. Default 0.</summary>
    public int BrotliVersionNumber { get; init; }

    /// <summary><c>zstd_version</c>: the zstd version, such as <c>1.6.0</c>. Default <see langword="null"/>.</summary>
    public string? ZstdVersion { get; init; }

    /// <summary><c>zstd_ver_num</c>: the zstd version as <c>XXYYZZ</c> in decimal. Default 0.</summary>
    public int ZstdVersionNumber { get; init; }

    /// <summary><c>libssh_version</c>: the SSH library and version, such as <c>libssh2/1.11.1</c>. Default <see langword="null"/>.</summary>
    public string? LibsshVersion { get; init; }
}
