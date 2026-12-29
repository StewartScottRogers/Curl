namespace Curl.Api;

/// <summary>
/// One request <see cref="CurlClient.SendAsync"/> performs: the method, the URL, the headers in the
/// order and casing given, and an optional in-memory body. Immutable; change one part with a
/// <see langword="with"/> expression.
/// </summary>
public sealed partial record CurlRequest
{
    /// <summary>A request with no headers and no body.</summary>
    /// <param name="method">The request method.</param>
    /// <param name="url">The URL, passed to the engine as given (<c>CURLOPT_URL</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> or <paramref name="url"/> is <see langword="null"/>.</exception>
    public CurlRequest(HttpMethod method, string url)
    {
        Method = method;
        Url = url;
    }

    /// <summary>
    /// The request method: <c>GET</c> and <c>HEAD</c> map to libcurl's own, <c>POST</c> to
    /// <c>CURLOPT_POST</c>, any other to <c>CURLOPT_CUSTOMREQUEST</c>. A <c>PUT</c> with a <see cref="Body"/> that is
    /// not multipart is an upload, as <c>curl -T</c>, but to an extension's scheme that takes only <c>-d</c>.
    /// </summary>
    public HttpMethod Method
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>The URL (<c>CURLOPT_URL</c>), passed to the engine unparsed so every URL curl takes is accepted.</summary>
    public string Url
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// The request headers (<c>CURLOPT_HTTPHEADER</c>), sent in this order with this casing,
    /// duplicates included. An empty value removes the header, as <c>curl -H "Name:"</c> does (the line
    /// <c>Name:</c>); to send a header with no value on purpose, name it in <see cref="EmptyHeaders"/>. Default: none.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Names of headers sent with no value, each as the <c>CURLOPT_HTTPHEADER</c> line <c>Name;</c> after
    /// <see cref="Headers"/>, as <c>curl -H "Name;"</c> does. Default: none.
    /// </summary>
    public IReadOnlyList<string> EmptyHeaders
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Names of default headers libcurl adds that the request removes, each sent as the
    /// <c>CURLOPT_HTTPHEADER</c> line <c>Name:</c> after <see cref="Headers"/>. Default: none.
    /// </summary>
    public IReadOnlyList<string> RemovedHeaders
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// Curl's extension options (ADR-1625), as <c>curl --extended-help</c> lists them: each pair is an option's long
    /// name (<c>graphql</c>, or <c>--graphql</c>) and its value, or <see langword="null"/> for a flag such as
    /// <c>sse</c> (a flag ignores any value given, as on the command line). They are refused as the command line
    /// refuses them, with <see cref="Codes.CurlCode.FailedInit"/> (exit 2) and the text curl prints after
    /// <c>curl: </c>: an unknown name (<c>option --name: is unknown</c>, which every name is while the
    /// <c>CURL_EXTENSIONS</c> environment variable is <c>0</c>), a missing value (<c>option --name: requires parameter</c>),
    /// and options the extensions refuse together or a value an extension refuses. An option given twice keeps its
    /// last value. <c>ratelimit-pace</c> paces the <see cref="CurlClient"/>, as it paces one command line: a request to an origin whose quota an earlier request on the same client saw used
    /// up waits in <see cref="CurlClient.SendAsync(CurlRequest, CancellationToken)"/> until the quota resets (ADR-1629).
    /// Default: none.
    /// </summary>
    /// <example><code>new CurlRequest(HttpMethod.Post, url) { ExtensionOptions = [new("graphql", "{ hello }"), new("sse", null)] }</code></example>
    public IReadOnlyList<KeyValuePair<string, string?>> ExtensionOptions
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    } = [];

    /// <summary>
    /// The transfer's standard input, which an extension's hook reads as the console's <c>-d @-</c> reads the process's (ADR-1633,
    /// ADR-1636): the typed lines of <c>ws-repl</c>. The client reads it as UTF-8 text lines and does not close it; at its end
    /// <c>ws-repl</c> sends the WebSocket close. <see langword="null"/> gives the hooks an empty stream, so a <c>ws-repl</c>
    /// session ends at once with its close. Only the request's extension options read it. Default <see langword="null"/>.
    /// </summary>
    /// <example><code>new CurlRequest(HttpMethod.Get, "ws://127.0.0.1:8080/chat") { ExtensionOptions = [new("ws-repl", null)], StandardInput = new MemoryStream("hello\n"u8.ToArray()) }</code></example>
    public Stream? StandardInput { get; init; }

    /// <summary>
    /// Where an extension's hook writes what it tells the user, as the console's standard error (ADR-1635, ADR-1636): the sign-in
    /// line of <c>oauth2-device</c> and the errors of <c>graphql</c>. The writer is not closed. <see langword="null"/> discards
    /// them (<see cref="TextWriter.Null"/>); the host process's own standard error is never written. Default <see langword="null"/>.
    /// </summary>
    /// <example><code>new CurlRequest(HttpMethod.Get, url) { ExtensionOptions = [new("oauth2-device", "...")], StandardError = Console.Error }</code></example>
    public TextWriter? StandardError { get; init; }

    /// <summary>
    /// The request body, or <see langword="null"/> for none: bytes (<c>CURLOPT_POSTFIELDS</c> with
    /// their size; a byte array converts implicitly), a stream (<see cref="CurlContent.FromStream"/>) or a
    /// multipart body (<see cref="CurlMultipartContent"/>).
    /// To a scheme curl or an extension uploads to (<c>ftp</c>, <c>smtp</c>, <c>s3</c>, <c>kafka</c> and the like) a body is an
    /// upload whatever the method. Elsewhere a body sent with a method other than <c>POST</c> keeps that method, but a
    /// <c>PUT</c> that is an upload (<see cref="Method"/>). Default <see langword="null"/>.
    /// </summary>
    public CurlContent? Body { get; init; }
}
