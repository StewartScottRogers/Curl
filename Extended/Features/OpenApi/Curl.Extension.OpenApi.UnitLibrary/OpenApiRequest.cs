namespace Curl.Extension.OpenApi;

/// <summary>
/// Builds the curl arguments that call an operation with the <c>name=value</c> arguments given (OpenAPI 3.1
/// §4.8.8.1, §4.8.12, §4.8.13): each value that names a parameter goes in its place by its style, and the rest
/// become the request body.
/// </summary>
internal static class OpenApiRequest
{
    private static readonly string[] SegmentsNamingAnotherResource = ["", ".", ".."];
    private static readonly string[] BodyOptions = ["--data", "--json", "--form", "--upload-file", "--config", "--expand-"];

    /// <summary>Gives the request's curl arguments: the method, the URL, then headers, cookies and body.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="serverUrl">The server URL to use in place of the operation's, or <see langword="null" />.</param>
    /// <param name="values">Each name's values, in command-line order.</param>
    /// <param name="otherArguments">The command line's other arguments for this request, which may give the body.</param>
    /// <returns>The arguments.</returns>
    internal static IReadOnlyList<string> Arguments(OpenApiOperation operation, string? serverUrl, OrderedDictionary<string, List<string>> values, IReadOnlyList<string> otherArguments)
    {
        string path = operation.Path;
        List<string> query = [];
        List<string> headers = [];
        List<string> cookies = [];
        foreach (OpenApiParameter parameter in operation.Parameters)
        {
            if (!values.Remove(parameter.Name, out List<string>? given))
            {
                if (parameter.Required)
                {
                    throw OpenApiFailure.Of($"operation {operation.Id} needs parameter {parameter.Name}");
                }

                continue;
            }

            string serialized = Serialized(operation, parameter, given);
            switch (parameter.In)
            {
                case "path":
                    path = path.Replace($"{{{parameter.Name}}}", serialized, StringComparison.Ordinal);
                    break;
                case "query":
                    query.Add(serialized);
                    break;
                case "header":
                    headers.Add(Header(parameter.Name, serialized));
                    break;
                default:
                    cookies.Add(serialized);
                    break;
            }
        }

        RefuseDotSegments(operation, path);
        return Assemble(operation.Method, Url(serverUrl ?? operation.ServerUrl, path, query), headers, cookies, Body(operation, values, otherArguments));
    }

    // curl's -H "name:" removes the header; "name;" sends it empty.
    private static string Header(string name, string value) => string.IsNullOrWhiteSpace(value) ? $"{name};" : $"{name}: {value}";

    private static string Serialized(OpenApiOperation operation, OpenApiParameter parameter, IReadOnlyList<string> given)
    {
        if (parameter.In == "path" && given.Contains(string.Empty))
        {
            throw OpenApiFailure.Of($"path parameter {parameter.Name} of operation {operation.Id} is empty, so the request would address another resource");
        }

        return OpenApiParameterSerializer.Serialize(parameter, given);
    }

    // curl removes "." and ".." segments, and an empty one names the collection, so a value that makes one would send
    // the request to another resource (EXT-295). Values are percent-encoded, so none adds a "/" of its own.
    private static void RefuseDotSegments(OpenApiOperation operation, string path)
    {
        (string template, string segment) = operation.Path.Split('/').Zip(path.Split('/')).FirstOrDefault(AddressesAnotherResource);
        if (template is not null)
        {
            throw OpenApiFailure.Of($"the path parameters of operation {operation.Id} turn {template} into \"{segment}\", which would address another resource");
        }
    }

    private static bool AddressesAnotherResource((string Template, string Sent) segment) =>
        segment.Template.Contains('{', StringComparison.Ordinal) && SegmentsNamingAnotherResource.Contains(segment.Sent);

    private static List<string> Assemble(string method, string url, List<string> headers, List<string> cookies, IReadOnlyList<string> body)
    {
        List<string> arguments = [.. MethodArguments(method, body.Count > 0), url];
        arguments.AddRange(url.AsSpan().IndexOfAny("[]{}") >= 0 ? ["--globoff"] : []);
        arguments.AddRange(headers.SelectMany(header => new[] { "-H", header }));
        arguments.AddRange(cookies.Count > 0 ? ["-b", string.Join("; ", cookies)] : []);
        arguments.AddRange(body);
        return arguments;
    }

    private static string Url(string serverUrl, string path, List<string> query)
    {
        if (!serverUrl.Contains("://", StringComparison.Ordinal))
        {
            throw OpenApiFailure.Of($"server URL {serverUrl} is relative; give --openapi-server <url>");
        }

        return serverUrl.TrimEnd('/') + path + (query.Count > 0 ? "?" + string.Join('&', query) : string.Empty);
    }

    private static IReadOnlyList<string> Body(OpenApiOperation operation, OrderedDictionary<string, List<string>> values, IReadOnlyList<string> otherArguments)
    {
        RefuseAMissingBody(operation, values.Count, otherArguments);
        if (values.Count > 0 && operation.RequestBody is null)
        {
            throw OpenApiFailure.Of($"operation {operation.Id} has no parameter or request body for {values.GetAt(0).Key}");
        }

        return operation.RequestBody?.Arguments(values) ?? [];
    }

    private static void RefuseAMissingBody(OpenApiOperation operation, int properties, IReadOnlyList<string> otherArguments)
    {
        if (properties == 0 && operation.RequestBody is { Required: true } && !otherArguments.Any(MayGiveABody))
        {
            throw OpenApiFailure.Of($"operation {operation.Id} needs a request body; give its properties as name=value");
        }
    }

    // Errs towards yes: a wrong yes sends what was asked, a wrong no would refuse a request that has its body.
    private static bool MayGiveABody(string argument) =>
        BodyOptions.Any(option => argument.StartsWith(option, StringComparison.Ordinal))
        || (argument.Length > 1 && argument[0] == '-' && argument[1] != '-' && argument.AsSpan().ContainsAny("dFTK"));

    private static IReadOnlyList<string> MethodArguments(string method, bool hasBody) => (method, hasBody) switch
    {
        ("head", _) => ["-I"],
        ("get", false) or ("post", true) => [],
        _ => ["-X", method.ToUpperInvariant()],
    };
}
