using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Works out the URL a <c>-T</c> / <c>--upload-file</c> transfer is sent to, as curl 8.21.0's
/// <c>setup_transfer_upload</c> does before it opens the upload source: the local file name is
/// appended by <see cref="UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile"/>, and the result is
/// parsed with <see cref="CurlUrl"/> and written back out normalised. Nothing here reads the file
/// system.
/// </summary>
public static class UploadTransferUrl
{
    /// <summary>
    /// curl 8.21.0's message when the URL of a <c>-T</c> upload cannot be parsed, measured on
    /// <c>-T nosuchfile "http://h/d ir/"</c> (exit 3). It differs from the transfer's own
    /// malformed-URL message.
    /// </summary>
    public const string MalformedUrlMessage = "URL using bad/illegal format or missing URL";

    /// <summary>
    /// Resolves the URL <paramref name="uploadFile"/> is uploaded to.
    /// </summary>
    /// <param name="url">The URL as typed.</param>
    /// <param name="uploadFile">The <c>-T</c> value paired with <paramref name="url"/>; not empty.</param>
    /// <param name="transferUrl">
    /// The URL to transfer: <paramref name="url"/> unchanged for an upload from standard input
    /// (<c>-</c> or <c>.</c>); otherwise the URL with the file name appended when its path names no
    /// file, normalised as curl writes it back: the scheme lower case and guessed (<c>http</c>) when
    /// absent, <c>http:/host</c> read as <c>http://host</c>, an absent path written as <c>/</c> and
    /// dot segments removed. The host of an <c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c> or <c>abfss</c> URL (a bucket
    /// or storage account name) stays as typed, except that a numeric spelling of an Azure emulator's IPv4 address
    /// (a first octet other than 0, such as <c>0x7f000001</c>) is written as the dotted quad.
    /// The empty string when the URL cannot be parsed, which is what curl's
    /// <c>%{url_effective}</c> prints then.
    /// </param>
    /// <returns>
    /// <see langword="false"/> when <see cref="CurlUrl"/> rejects the URL, which curl reports with
    /// <see cref="CurlExitCode.UrlMalformat"/> and <see cref="MalformedUrlMessage"/> before the upload
    /// source is opened, even when nothing was appended.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="url"/> or <paramref name="uploadFile"/> is <see langword="null"/>.
    /// </exception>
    public static bool TryResolve(string url, string uploadFile, out string transferUrl)
    {
        if (UploadUrl.IsStandardInput(uploadFile))
        {
            ArgumentNullException.ThrowIfNull(url);
            transferUrl = url;
            return true;
        }

        string appended = UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile(url, uploadFile);
        // curl parses the URL as typed before it appends: "http://" is refused, though "http:///f" would name the host f (BL-7194).
        if (!CurlUrl.TryParse(url, pathAsIs: false, out _) || !CurlUrl.TryParse(appended, pathAsIs: false, out CurlUrl? parsed))
        {
            transferUrl = string.Empty;
            return false;
        }

        transferUrl = Format(parsed);
        return true;
    }

    /// <summary>
    /// Writes <paramref name="url"/> back out from its parts, as curl's <c>curl_url_get</c> writes a
    /// whole URL. A port equal to the scheme's default is left out unless it was typed, which curl
    /// keeps; the host is written as <see cref="CurlUrl.Host"/> holds it, except that the host of an
    /// <c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c> or <c>abfss</c> URL is written as typed, unless
    /// <see cref="IsAzureEmulatorAddress"/> says it is an emulator's address.
    /// </summary>
    private static string Format(CurlUrl url)
    {
        StringBuilder text = new(url.Scheme);
        text.Append("://");
        AppendUserInformation(text, url);
        AppendHost(text, url);
        if (url.PortWasWritten)
        {
            text.Append(':').Append(url.Port);
        }

        if (!url.AbsolutePath.StartsWith('/'))
        {
            text.Append('/');
        }

        text.Append(url.AbsolutePath);
        if (url.Query is { } query)
        {
            text.Append('?').Append(query);
        }

        if (url.Fragment is { } fragment)
        {
            text.Append('#').Append(fragment);
        }

        return text.ToString();
    }

    private static void AppendUserInformation(StringBuilder text, CurlUrl url)
    {
        if (url.User is not { } user)
        {
            return;
        }

        text.Append(user);
        if (url.Password is { } password)
        {
            text.Append(':').Append(password);
        }

        if (url.Options is { } options)
        {
            text.Append(';').Append(options);
        }

        text.Append('@');
    }

    private static void AppendHost(StringBuilder text, CurlUrl url)
    {
        if (url.ZoneId is { } zoneId)
        {
            text.Append(url.Host.AsSpan(0, url.Host.Length - 1)).Append("%25").Append(zoneId).Append(']');
            return;
        }

        text.Append(HostToWrite(url));
    }

    // The host of an s3 or gs URL is a bucket name, and that of an az, abfs or abfss URL a storage account name, so
    // it is written as typed: CurlUrl.Host would turn an all-digit or hex name into a dotted quad, and the upload
    // would go to another bucket or account (ADR-1445, ADR-1489).
    private static string HostToWrite(CurlUrl url)
    {
        string host = CloudStorageHostAsTyped(url);
        return host.Length == 0 || host[0] == '[' || IsAzureEmulatorAddress(url) ? url.Host : host;
    }

    // An az, abfs or abfss host CurlUrl read as an IPv4 address with a first octet other than 0 is an emulator's
    // address, never an account name (the Azure Storage URL mapping's rule), and only the dotted quad resolves.
    private static bool IsAzureEmulatorAddress(CurlUrl url) =>
        IsAzureStorageScheme(url.Scheme)
        && IPAddress.TryParse(url.Host, out _)
        && !url.Host.StartsWith("0.", StringComparison.Ordinal);

    private static bool IsAzureStorageScheme(string scheme) => scheme is "az" or "abfs" or "abfss";

    private static bool IsCloudStorageScheme(string scheme) => scheme is "s3" or "gs" || IsAzureStorageScheme(scheme);

    // The host text of an "s3://", "gs://", "az://", "abfs://" or "abfss://" URL, without user information and port;
    // empty for any other URL.
    private static string CloudStorageHostAsTyped(CurlUrl url)
    {
        string prefix = url.Scheme + "://";
        if (!IsCloudStorageScheme(url.Scheme) || !url.OriginalString.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        string authority = url.OriginalString[prefix.Length..].Split('/', '?', '#')[0];
        return authority[(authority.LastIndexOf('@') + 1)..].Split(':')[0];
    }
}
