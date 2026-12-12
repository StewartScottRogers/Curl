namespace Curl.Api;

// The factory members that run the console's argument expanders (--openapi and --http-file, ADR-1630).
public sealed partial record CurlRequest
{
    /// <summary>
    /// The request the console's <c>--openapi &lt;description&gt; --operation &lt;operationId&gt; [--openapi-server &lt;server&gt;] name=value...</c>
    /// would send (ADR-1040, ADR-1630): the same expander turns the operation into curl arguments and the console's own
    /// parser reads them, so the method, the URL with its path and query, the header and cookie parameters and the body
    /// are what the console sends. The request is built, not sent; give it to <see cref="CurlClient.SendAsync"/>.
    /// </summary>
    /// <param name="descriptionPath">The path of the OpenAPI 3.x description, JSON or YAML, read from disk as the console reads it.</param>
    /// <param name="operationId">The operation's <c>operationId</c>.</param>
    /// <param name="server">A server URL to use in place of the description's (<c>--openapi-server</c>), or <see langword="null"/>.</param>
    /// <param name="parameters">The <c>name</c> and value of each parameter, and of each property of the request body, in command-line order; a name given twice is an array. Default: none.</param>
    /// <returns>The request.</returns>
    /// <exception cref="Errors.CurlException">
    /// The console would refuse the command line, with the console's exit code (<see cref="Codes.CurlCode"/>) and the text
    /// it prints after <c>curl: </c>: <see cref="Codes.CurlCode.FailedInit"/> for an unknown operation, a missing required
    /// parameter, a relative server URL or an unusable description, <see cref="Codes.CurlCode.ReadError"/> for a body file it
    /// cannot read, and an unknown <c>--openapi</c> option while the <c>CURL_EXTENSIONS</c> environment variable is <c>0</c>.
    /// </exception>
    /// <example><code>CurlRequest request = CurlRequest.FromOpenApi("petstore.json", "getPet", parameters: [new("petId", "7")]);</code></example>
    public static CurlRequest FromOpenApi(string descriptionPath, string operationId, string? server = null, IEnumerable<KeyValuePair<string, string>>? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(descriptionPath);
        ArgumentNullException.ThrowIfNull(operationId);
        return ExpandedCommandLineRequests.FromOpenApi(descriptionPath, operationId, server, parameters ?? [], ExpandedCommandLineRequests.ProcessEnvironment, ExpandedCommandLineRequests.DiskReader).Single();
    }

    /// <summary>
    /// The requests the console's <c>--http-file &lt;path&gt; [--http-env &lt;environment&gt;]</c> would send, one for each request in
    /// the <c>.http</c> file, in file order (ADR-1040, ADR-1630). The requests are built, not sent; give each to
    /// <see cref="CurlClient.SendAsync"/>.
    /// </summary>
    /// <param name="path">The path of the <c>.http</c> file.</param>
    /// <param name="environment">The environment of <c>http-client.env.json</c> beside the file whose variables are set first (<c>--http-env</c>), or <see langword="null"/>.</param>
    /// <returns>The requests.</returns>
    /// <exception cref="Errors.CurlException">
    /// The console would refuse the command line, with the console's exit code and the text it prints after <c>curl: </c>:
    /// <see cref="Codes.CurlCode.FailedInit"/> for a file it cannot read, one with no request or an environment it cannot find, and
    /// <see cref="Codes.CurlCode.ReadError"/> for a <c>&lt; file</c> body it cannot read.
    /// </exception>
    /// <example><code>IReadOnlyList&lt;CurlRequest&gt; requests = CurlRequest.FromHttpFile("api.http", environment: "dev");</code></example>
    public static IReadOnlyList<CurlRequest> FromHttpFile(string path, string? environment = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        return ExpandedCommandLineRequests.FromHttpFile(path, environment, ExpandedCommandLineRequests.ProcessEnvironment, ExpandedCommandLineRequests.DiskReader);
    }
}
