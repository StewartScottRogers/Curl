using System.Runtime.Versioning;
using Curl.Core.FileSystem;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Har;

/// <summary>
/// The <c>--har &lt;file&gt;</c> transfer hook (ADR-1146). It copies each HTTP transfer's response body on its
/// way to curl's output, and when the transfer ends adds an entry to the archive (HAR 1.2, "entries") and
/// writes the whole archive to the file again, so the file always holds every transfer of the option group so
/// far. A transfer that is not HTTP passes through unrecorded. A file that cannot be written fails the
/// transfer with exit 23, as curl fails one whose output cannot be written.
/// </summary>
/// <param name="path">The file the archive is written to.</param>
/// <param name="setsOwnerOnlyMode">Whether a file this hook creates gets the owner-only Unix mode <c>0600</c>, which throws on Windows.</param>
/// <param name="restrictToOwner">Restricts the opened file, which may have existed with a wider mode; <see cref="OwnerOnlyFile.RestrictToOwner(Stream)"/> when <see langword="null"/>.</param>
internal sealed class HarTransferHook(string path, bool setsOwnerOnlyMode, Action<Stream>? restrictToOwner = null) : ITransferHook
{
    private readonly Action<Stream> _restrictToOwner = restrictToOwner ?? OwnerOnlyFile.RestrictToOwner;

    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    /// <summary>Initializes a new instance of the <see cref="HarTransferHook"/> class; the file, new or existing, is owner-only (<c>0600</c>) wherever the platform has Unix modes (EXT-206, EXT-221).</summary>
    /// <param name="path">The file the archive is written to.</param>
    public HarTransferHook(string path)
        : this(path, !OperatingSystem.IsWindows())
    {
    }

    /// <summary>The <c>User-Agent</c> curl sends when <c>-A</c> is not given.</summary>
    internal const string DefaultUserAgent = "curl/8.24.0";

    /// <summary>What a recorded URL puts in place of a user and password (ADR-1134 uses the same text for <c>url.full</c>).</summary>
    internal const string RedactedUserInfo = "REDACTED:REDACTED";

    /// <summary>Puts <see cref="RedactedUserInfo" /> in place of any user information in <paramref name="url" />, and redacts its credential parameters (ADR-1689).</summary>
    /// <param name="url">The URL as given.</param>
    /// <returns>The URL with no credentials; a URL with none is returned unchanged.</returns>
    internal static string Redacted(string url)
    {
        var schemeEnd = url.IndexOf("://", StringComparison.Ordinal);
        var firstDelimiter = url.IndexOfAny(['/', '?', '#']);
        var authorityStart = schemeEnd >= 0 && (firstDelimiter < 0 || schemeEnd < firstDelimiter) ? schemeEnd + 3 : 0;
        var authorityEnd = url.IndexOfAny(['/', '?', '#'], authorityStart);
        var authority = authorityEnd < 0 ? url[authorityStart..] : url[authorityStart..authorityEnd];
        var at = authority.LastIndexOf('@');
        var withoutUserInfo = at < 0 ? url : url[..authorityStart] + RedactedUserInfo + url[(authorityStart + at)..];
        return CredentialQueryRedactor.Redacted(withoutUserInfo);
    }

    private readonly List<HarExchange> _exchanges = [];

    private readonly SemaphoreSlim _writing = new(1, 1);

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (context.Http is null)
        {
            return await next(context);
        }

        var started = context.TimeProvider.GetUtcNow();
        await using BodyCopyingStream received = new(context.Output);
        var result = await next(context.WithOutputs(received, context.HeaderOutput, context.DumpHeaderOutput));
        HarExchange exchange = new(
            started,
            MethodOf(context, result.Report),
            Redacted(result.Report?.EffectiveUrl ?? context.Url.OriginalString),
            RequestHeadersOf(context.Http),
            context.Http.Body as BytesBody,
            RedactedRedirect(result),
            received.Copied(),
            context.TimeProvider.TimestampFrequency);
        return await RecordAsync(exchange, context.CancellationToken) ? result : WriteFailure(result);
    }

    /// <summary>The result as the archive keeps it: the redirect URL, if any, with no user information.</summary>
    private static TransferResult RedactedRedirect(TransferResult result) =>
        result.Report?.RedirectUrl is { } redirect ? result with { Report = result.Report with { RedirectUrl = Redacted(redirect) } } : result;

    private static string MethodOf(ITransferContext context, TransferReport? report) =>
        report?.Method ?? context.Http!.CustomMethod ?? DefaultMethodOf(context);

    private static string DefaultMethodOf(ITransferContext context) => context switch
    {
        { NoBody: true } => "HEAD",
        { Upload: not null } => "PUT",
        { Http.Body: not null } => "POST",
        _ => "GET",
    };

    private static List<KeyValuePair<string, string>> RequestHeadersOf(HttpRequestOptions http)
    {
        var given = http.Headers.Select(FieldOf).OfType<KeyValuePair<string, string>>().ToList();
        List<KeyValuePair<string, string>> headers = [];
        AddUnlessGiven(headers, given, "User-Agent", http.UserAgent ?? DefaultUserAgent);
        AddUnlessGiven(headers, given, "Referer", http.Referer);
        AddUnlessGiven(headers, given, "Cookie", http.CookieStrings);
        headers.AddRange(given);
        return headers;
    }

    private static void AddUnlessGiven(List<KeyValuePair<string, string>> headers, List<KeyValuePair<string, string>> given, string name, string? value)
    {
        if (value is not null && !given.Any(field => field.Key.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            headers.Add(new(name, value));
        }
    }

    /// <summary>Reads a <c>-H</c> line as the field it sends: none for <c>Name:</c>, which removes a field, or <c>Name;</c>.</summary>
    private static KeyValuePair<string, string>? FieldOf(string line)
    {
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        var value = colon < 0 ? string.Empty : line[(colon + 1)..].Trim();
        return value.Length == 0 ? null : new(line[..colon].Trim(), value);
    }

    /// <summary>The options the archive file is opened with: created owner-only (<c>0600</c>) when the modes are set; the archive holds cookies and API keys (EXT-206).</summary>
    internal FileStreamOptions ArchiveCreateOptions()
    {
#pragma warning disable CA1416 // Reached only when setsOwnerOnlyMode is true, which is never on Windows.
        return setsOwnerOnlyMode ? OwnerOnlyArchiveCreateOptions() : new() { Mode = FileMode.Create, Access = FileAccess.Write };
#pragma warning restore CA1416
    }

    [UnsupportedOSPlatform("windows")]
    private static FileStreamOptions OwnerOnlyArchiveCreateOptions() =>
        new() { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = OwnerReadWrite };

    private async Task<bool> RecordAsync(HarExchange exchange, CancellationToken cancellationToken)
    {
        await _writing.WaitAsync(cancellationToken);
        try
        {
            _exchanges.Add(exchange);
            await using (var stream = new FileStream(path, ArchiveCreateOptions()))
            {
                _restrictToOwner(stream);
                await stream.WriteAsync(HarDocument.Write(_exchanges), cancellationToken);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            _writing.Release();
        }
    }

    private TransferResult WriteFailure(TransferResult result) =>
        TransferResult.Failure(CurlExitCode.WriteError, $"Failed writing the HAR file {path}", result.BytesTransferred) with { Report = result.Report };
}
