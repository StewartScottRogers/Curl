using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Runs transfers through every hook the catalogue activates for the options given, in the catalogue's order, against a
/// stand-in for curl's handler that answers by path, and records the requests that reach it.
/// </summary>
internal sealed class HookedCacheTransfer(string cacheDirectory) : IProtocolHandler
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    public const string Fresh = "Cache-Control: max-age=600";

    public Dictionary<string, string[]> Replies { get; } = [];

    public List<ITransferContext> Requests { get; } = [];

    /// <summary>The redirect URL the stand-in reports for a path, as curl's handler works it out.</summary>
    public Dictionary<string, string> RedirectUrls { get; } = [];

    public Dictionary<string, string> Options { get; } = new() { [HttpCacheExtension.Option.Name] = cacheDirectory };

    public ExtensionConnectionOverrides Overrides { get; set; } = ExtensionConnectionOverrides.None;

    public IReadOnlyCollection<string> SupportedSchemes => ["http"];

    public async Task<(TransferResult Result, string Body)> RunAsync(string url, Curl.Protocol.Abstractions.HttpRequestOptions? http = null, ProxyEndpoint? proxy = null, bool pathAsIs = false, System.Net.NetworkCredential? credentials = null)
    {
        var values = new ExtensionOptionValues(Options, connectionOverrides: Overrides);
        var hooks = TransferHooks.ActivatedBy(values, ExtensionTransferHookCatalogue.Entries);
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url, pathAsIs: pathAsIs),
            Output = output,
            HeaderOutput = new MemoryStream(),
            Http = http ?? new Curl.Protocol.Abstractions.HttpRequestOptions(),
            Proxy = proxy,
            Credentials = credentials,
            PathAsIs = pathAsIs,
            TimeProvider = new FixedTimeProvider(Noon),
        };
        var result = await hooks.Around(this).ExecuteAsync(context);
        return (result, Encoding.Latin1.GetString(output.ToArray()));
    }

    /// <summary>A reply is the status code, the body and any header lines; a path with none echoes itself, fresh.</summary>
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        Requests.Add(context);
        var sent = context.Http!.RequestTarget ?? context.Url.AbsolutePath;
        var reply = Replies.GetValueOrDefault(sent) ?? ["200", sent, Fresh];
        var code = int.Parse(reply[0], System.Globalization.CultureInfo.InvariantCulture);
        var fields = reply.Skip(2).Select(line => line.Split(": ", 2)).Select(parts => new KeyValuePair<string, string>(parts[0], parts[1])).ToList();
        if (context.HeaderOutput is { } headerOutput)
        {
            await headerOutput.WriteAsync(Encoding.Latin1.GetBytes($"HTTP/1.1 {code} X\r\n{string.Concat(reply.Skip(2).Select(line => line + "\r\n"))}\r\n"));
        }

        // curl's handler discards the body of a redirect it follows.
        var body = context.Http.FollowRedirects && code is >= 300 and < 400 ? string.Empty : reply[1];
        await context.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
        return TransferResult.Success(body.Length) with { Report = new TransferReport { ResponseCode = code, ResponseHeaders = fields, RedirectUrl = RedirectUrls.GetValueOrDefault(sent) } };
    }
}
