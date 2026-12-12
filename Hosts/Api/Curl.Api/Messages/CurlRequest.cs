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
    /// <c>CURLOPT_POST</c>, any other to <c>CURLOPT_CUSTOMREQUEST</c>.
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
    /// The request body, or <see langword="null"/> for none: bytes (<c>CURLOPT_POSTFIELDS</c> with
    /// their size; a byte array converts implicitly), a stream (<see cref="CurlContent.FromStream"/>) or a
    /// multipart body (<see cref="CurlMultipartContent"/>).
    /// A body sent with a method other than <c>POST</c> keeps that method. Default <see langword="null"/>.
    /// </summary>
    public CurlContent? Body { get; init; }
}
