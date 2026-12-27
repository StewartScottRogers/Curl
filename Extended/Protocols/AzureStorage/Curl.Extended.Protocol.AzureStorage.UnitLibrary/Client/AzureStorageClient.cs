using System.Text;
using Curl.Extended.Protocol.AzureStorage.Bodies;
using Curl.Extended.Protocol.AzureStorage.Http;
using Curl.Extended.Protocol.AzureStorage.Requests;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>
/// Sends one Azure Storage REST request per connection, over HTTPS on port 443, or in plain HTTP on port 80 for an <c>abfs://</c> URL (ADR-1105, ADR-1591): each request is addressed,
/// versioned and authorized by <see cref="AzureStorageRequestAuthorizer"/>, and a response of 300 or above becomes a failure
/// naming the <c>Error</c> body's code ("Status and error codes").
/// </summary>
/// <param name="connector">Opens the connection to the endpoint.</param>
/// <param name="context">The transfer, for its proxy, events and cancellation.</param>
/// <param name="authorizer">Addresses and authorizes each request.</param>
/// <param name="credential">What authorizes each request.</param>
/// <param name="headReporter">Shows the heads and keeps what <c>-w</c> reports about the response.</param>
internal sealed class AzureStorageClient(IConnector connector, ITransferContext context, AzureStorageRequestAuthorizer authorizer, AzureStorageCredential credential, AzureStorageHttpHeadReporter headReporter)
{
    /// <summary>Gives the endpoint of an operation on <paramref name="path"/>: its query first, then the URL's own query.</summary>
    /// <param name="endpoint">The URL's endpoint.</param>
    /// <param name="path">The resource path, percent-encoded.</param>
    /// <param name="operationQuery">The operation's query parameters, percent-encoded, without a <c>?</c>; empty for none.</param>
    /// <returns>The endpoint of the operation.</returns>
    internal static AzureStorageEndpoint Operation(AzureStorageEndpoint endpoint, string path, string operationQuery) =>
        endpoint with { Path = path, Query = string.Join('&', new[] { operationQuery, endpoint.Query }.Where(part => part.Length > 0)) };

    /// <summary>Gives the first of <paramref name="selectors"/> that names a parameter of <paramref name="query"/>, whatever its case and percent-encoding.</summary>
    /// <param name="query">The URL's query, percent-encoded, without a <c>?</c>.</param>
    /// <param name="selectors">The parameter names to look for, in lower case.</param>
    /// <returns>The name found, or <see langword="null"/> when the query has none of them.</returns>
    /// <exception cref="AzureStorageTransferException">Exit 3 when a name is not valid UTF-8 once decoded.</exception>
    internal static string? SelectorIn(string query, IReadOnlyList<string> selectors)
    {
        string[] names = [.. query.Split('&').Select(pair => TextOf(pair.Split('=')[0], "query"))];
        return selectors.FirstOrDefault(selector => names.Contains(selector, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Sends a request and reads its successful response.</summary>
    /// <typeparam name="T">What the response gives.</typeparam>
    /// <param name="method">The method.</param>
    /// <param name="endpoint">Where the request goes.</param>
    /// <param name="headers">The header fields to send after the authorizer's.</param>
    /// <param name="body">The body, or <see langword="null"/> for none.</param>
    /// <param name="readResponse">Reads the response, whose status is below 300, while the connection is open.</param>
    /// <returns>What <paramref name="readResponse"/> gives.</returns>
    internal async Task<T> ExchangeAsync<T>(
        string method,
        AzureStorageEndpoint endpoint,
        IReadOnlyList<KeyValuePair<string, string>> headers,
        byte[]? body,
        Func<AzureStorageHttpResponse, Task<T>> readResponse)
    {
        AzureStorageAuthorizedRequest authorized = authorizer.Authorize(endpoint, credential, method, headers, body?.Length ?? 0);
        List<KeyValuePair<string, string>> fields = [.. authorized.Headers, .. headers];
        AzureStorageHttpRequest request = body is null
            ? new(method, authorized.Target, fields)
            : new(method, authorized.Target, fields, new MemoryStream(body), body.Length);
        ConnectTarget target = new(endpoint.Host, endpoint.Port, endpoint.UseTls) { Proxy = context.Proxy, Events = context.Events, DiagnosticLog = context.DiagnosticLog };
        ConnectResult connect = await connector.ConnectAsync(target, context.CancellationToken);
        if (connect.Connection is not { } connection)
        {
            throw new AzureStorageTransferException(connect.ExitCode, connect.ErrorMessage!);
        }

        // ConfigureAwait gives a struct to dispose, so the compiler adds no null check.
        await using (connection.ConfigureAwait(false))
        {
            AzureStorageHttpResponse response = await new AzureStorageHttpClientConnection(connection, headReporter).SendAsync(request, context.CancellationToken);
            if (response.StatusCode >= 300)
            {
                string errorBody = await ReadTextAsync(response);
                await WriteErrorBodyAsync(errorBody);
                throw ErrorOf(response.StatusCode, errorBody);
            }

            return await readResponse(response);
        }
    }

    /// <summary>Reads a response body as UTF-8 text.</summary>
    /// <param name="response">The response.</param>
    /// <returns>The body's text.</returns>
    internal async Task<string> ReadTextAsync(AzureStorageHttpResponse response)
    {
        using StreamReader reader = new(response.Body, Encoding.UTF8);
        return await reader.ReadToEndAsync(context.CancellationToken);
    }

    /// <summary>
    /// Writes an error response's body to the transfer's output when <c>--fail-with-body</c> is given, as curl writes the
    /// body before it fails (manual, "--fail-with-body"); with <c>--fail</c> or neither it writes nothing.
    /// </summary>
    /// <param name="errorBody">The error response's body.</param>
    /// <returns>A task that completes when the body is written, or at once when it is not.</returns>
    private async Task WriteErrorBodyAsync(string errorBody)
    {
        if (context.Http?.Fail == HttpFailMode.FailWithBody)
        {
            await context.Output.WriteAsync(Encoding.UTF8.GetBytes(errorBody), context.CancellationToken);
        }
    }

    /// <summary>
    /// Copies a blob's body to <paramref name="output"/>, telling the transfer's progress the bytes received so far after each
    /// read, once it is known to match every hash the service declared in <c>Content-MD5</c> or <c>x-ms-blob-content-md5</c>
    /// (ADR-1566); a body that contradicts one writes nothing.
    /// </summary>
    /// <param name="response">The Get Blob or Path Read response.</param>
    /// <param name="output">Where its bytes go.</param>
    /// <returns>The number of bytes copied.</returns>
    /// <exception cref="AzureStorageTransferException">Exit 8 when the body contradicts a declared hash.</exception>
    internal async Task<long> CopyAsync(AzureStorageHttpResponse response, Stream output)
    {
        WholeResultTransfer.RefuseDeclaredLength(output, response.FindHeader("Content-Length"));
        (long copied, string? contradicted) = await StorageDownloadVerification.CopyAsync(response.Body, output, StorageDownloadVerification.DeclaredBy(response.FindHeader, false), ReportDownloaded, context.CancellationToken);
        return contradicted is null ? copied : throw new AzureStorageTransferException(CurlExitCode.WeirdServerReply, $"The downloaded content does not match the hash Azure Storage declared in {contradicted}.");
    }

    /// <summary>Holds an upload to the length it has now, so that one whose source shrinks ends with exit 26.</summary>
    /// <param name="upload">The upload.</param>
    /// <returns>The upload to read blocks from.</returns>
    internal static StartLengthUpload StartLengthOf(Stream upload) => new(upload, (exitCode, message) => new AzureStorageTransferException(exitCode, message));

    /// <summary>Reads up to <paramref name="size"/> bytes of an upload, fewer only at its end.</summary>
    /// <param name="upload">The upload.</param>
    /// <param name="size">The most bytes to read.</param>
    /// <returns>The bytes read.</returns>
    /// <exception cref="AzureStorageTransferException">Exit 26 when the source shrank.</exception>
    internal async Task<byte[]> ReadBlockAsync(StartLengthUpload upload, int size) => await upload.ReadPieceAsync(size, context.CancellationToken);

    /// <summary>Writes names to <paramref name="output"/>, one per line.</summary>
    /// <param name="names">The names.</param>
    /// <param name="output">Where the lines go.</param>
    /// <returns>The number of bytes written.</returns>
    internal async Task<long> WriteLinesAsync(IEnumerable<string> names, Stream output)
    {
        byte[] lines = Encoding.UTF8.GetBytes(string.Concat(names.Select(name => ServerTextEscaping.EscapeListedName(name) + "\n")));
        await output.WriteAsync(lines, context.CancellationToken);
        return lines.Length;
    }

    /// <summary>Tells the transfer's progress the bytes sent so far, so a timeout counts them.</summary>
    /// <param name="sent">The running total of bytes sent.</param>
    internal void ReportUploaded(long sent) => context.Progress.ReportUploaded(sent, null);

    /// <summary>Tells the transfer's progress the bytes written so far, so a timeout counts them.</summary>
    /// <param name="written">The running total of bytes written.</param>
    internal void ReportDownloaded(long written) => context.Progress.ReportDownloaded(written, null);

    /// <summary>Records a listing's next token as sent, and gives it back.</summary>
    /// <param name="token">The token the page named, or <see langword="null"/> on the last page.</param>
    /// <param name="tokensSent">The tokens the listing has already sent.</param>
    /// <param name="kind">What the token is called in the message.</param>
    /// <returns>The token, or <see langword="null"/> when there is none.</returns>
    /// <exception cref="AzureStorageTransferException">Exit 8 when the token was already sent, since the listing could then never end.</exception>
    internal static string? NewTokenOf(string? token, HashSet<string> tokensSent, string kind) =>
        token is not null && !tokensSent.Add(token)
            ? throw new AzureStorageTransferException(CurlExitCode.WeirdServerReply, $"Azure Storage server repeated the {kind} \"{token}\", so the listing cannot end")
            : token;

    /// <summary>Gives the value of a body that was read, or throws exit 8 saying why it could not be.</summary>
    /// <typeparam name="T">The value the body holds.</typeparam>
    /// <param name="result">The parse result.</param>
    /// <returns>The value.</returns>
    internal static T ValueOf<T>(AzureStorageBodyParseResult<T> result)
        where T : class =>
        result.Value ?? throw new AzureStorageTransferException(CurlExitCode.WeirdServerReply, $"Azure Storage sent a body curl cannot read: {result.Failure}");

    /// <summary>Splits a percent-encoded <c>/first/rest</c> path into its decoded first segment and the decoded rest.</summary>
    /// <param name="path">The path, starting with <c>/</c>.</param>
    /// <returns>The first segment (the container or file system) and the remainder (the blob or path name), either possibly empty.</returns>
    /// <exception cref="AzureStorageTransferException">Exit 3 when the path is not valid UTF-8 once decoded.</exception>
    internal static (string First, string Remainder) Split(string path)
    {
        string decoded = TextOf(path, "path")[1..];
        int slash = decoded.IndexOf('/', StringComparison.Ordinal);
        return slash < 0 ? (decoded, string.Empty) : (decoded[..slash], decoded[(slash + 1)..]);
    }

    /// <summary>Refuses an endpoint whose path or query is not valid UTF-8 once percent-decoded, before anything is signed or sent (ADR-1429).</summary>
    /// <param name="endpoint">The URL's endpoint.</param>
    /// <exception cref="AzureStorageTransferException">Exit 3, naming the path or the query.</exception>
    internal static void RefuseNonUtf8(AzureStorageEndpoint endpoint)
    {
        TextOf(endpoint.Path, "path");
        TextOf(endpoint.Query, "query");
    }

    /// <summary>Percent-decodes a part of the URL.</summary>
    /// <param name="escaped">The percent-encoded part.</param>
    /// <param name="field">What the part names, for the failure's message.</param>
    /// <returns>The decoded text.</returns>
    /// <exception cref="AzureStorageTransferException">Exit 3 when the part is not valid UTF-8 once decoded.</exception>
    internal static string TextOf(string escaped, string field) =>
        UrlPercentDecoding.Utf8TextOf(escaped)
            ?? throw new AzureStorageTransferException(CurlExitCode.UrlMalformat, $"The Azure Storage {field} in the URL is not valid UTF-8");

    /// <summary>Gives the failure for an Azure Storage error: exit 22 with its code and message, or only the status when the body is no <c>Error</c>.</summary>
    /// <param name="statusCode">The response's status code.</param>
    /// <param name="body">The response body.</param>
    /// <returns>The failure.</returns>
    internal static AzureStorageTransferException ErrorOf(int statusCode, string body) =>
        (AzureStorageErrorParser.Parse(body).Value ?? AzureStorageJsonErrorParser.Parse(body).Value) is { } error
            ? new AzureStorageTransferException(CurlExitCode.HttpReturnedError, ServerTextEscaping.EscapeControlCharacters($"Azure Storage returned error {statusCode}: {error.Code}: {error.Message}"))
            : new AzureStorageTransferException(CurlExitCode.HttpReturnedError, $"Azure Storage returned error {statusCode}");
}
