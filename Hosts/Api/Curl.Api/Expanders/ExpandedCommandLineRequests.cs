using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Cli;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;
using Curl.Extension.Composition;

namespace Curl.Api;

/// <summary>
/// Builds <see cref="CurlRequest"/>s from a command line the console would run through its argument expanders
/// (ADR-1040): the same <see cref="ArgumentExpansion"/> over the same registered expanders, the same
/// <see cref="CommandLineParser"/>, and each <c>--next</c> group read as one request (ADR-1630). What the console
/// refuses is thrown as a <see cref="CurlException"/> with its exit code and its text after <c>curl: </c>.
/// </summary>
internal static class ExpandedCommandLineRequests
{
    private static readonly DefaultConfigFileSearch NoDefaultConfigFile = new(_ => null, false, null, null);

    /// <summary>Gets the process environment reader, a field so no method-group cache adds a branch.</summary>
    internal static Func<string, string?> ProcessEnvironment { get; } = Environment.GetEnvironmentVariable;

    /// <summary>Gets the reader of files the console reads: the disk, the same way it reads <c>-d @file</c>.</summary>
    internal static IDataFileReader DiskReader => DiskDataFileReader.ForProcess;

    /// <summary>The request <c>--openapi</c> expands to.</summary>
    /// <param name="descriptionPath">The description's path.</param>
    /// <param name="operationId">The operation.</param>
    /// <param name="server">The server URL, or <see langword="null"/>.</param>
    /// <param name="parameters">The parameter and body property values.</param>
    /// <param name="readEnvironmentVariable">Reads <c>CURL_EXTENSIONS</c>.</param>
    /// <param name="fileReader">Reads the files the expander and the parser name.</param>
    /// <returns>The requests, one for each group.</returns>
    internal static IReadOnlyList<CurlRequest> FromOpenApi(string descriptionPath, string operationId, string? server, IEnumerable<KeyValuePair<string, string>> parameters, Func<string, string?> readEnvironmentVariable, IDataFileReader fileReader)
    {
        List<string> arguments = ["--openapi", descriptionPath, "--operation", operationId];
        arguments.AddRange(server is null ? [] : ["--openapi-server", server]);
        arguments.AddRange(parameters.Select(parameter => $"{parameter.Key}={parameter.Value}"));
        return Read(arguments, readEnvironmentVariable, fileReader);
    }

    /// <summary>The requests <c>--http-file</c> expands to.</summary>
    /// <param name="path">The file's path.</param>
    /// <param name="environment">The <c>--http-env</c> name, or <see langword="null"/>.</param>
    /// <param name="readEnvironmentVariable">Reads <c>CURL_EXTENSIONS</c> and the variables the file names.</param>
    /// <param name="fileReader">Reads the files the expander and the parser name.</param>
    /// <returns>The requests, one for each group.</returns>
    internal static IReadOnlyList<CurlRequest> FromHttpFile(string path, string? environment, Func<string, string?> readEnvironmentVariable, IDataFileReader fileReader)
    {
        List<string> arguments = ["--http-file", path];
        arguments.AddRange(environment is null ? [] : ["--http-env", environment]);
        return Read(arguments, readEnvironmentVariable, fileReader);
    }

    private static IReadOnlyList<CurlRequest> Read(IReadOnlyList<string> arguments, Func<string, string?> readEnvironmentVariable, IDataFileReader fileReader)
    {
        CommandLineParseResult parsed = CommandLineParser.Parse(
            Expanded(arguments, readEnvironmentVariable, fileReader),
            CommandLineParser.PathExistsOnDisk,
            ConsolePasswordPrompt.ForProcessConsole,
            fileReader,
            NoDefaultConfigFile,
            OperatingSystem.IsWindows(),
            readEnvironmentVariable,
            actsAsQuicBuild: false);
        CommandLineRefusal? refusal = parsed.Refusal ?? parsed.RefusalAfterGroups;
        return refusal is null
            ? [.. parsed.Groups.SelectMany(group => group.Urls.Select(url => RequestOf(group, url)))]
            : throw RequestExtensionOptionReader.Refused(refusal);
    }

    /// <summary>The arguments after the expanders ran: unchanged under <c>CURL_EXTENSIONS=0</c>, so the parser refuses the option as unknown, as the console does.</summary>
    private static IReadOnlyList<string> Expanded(IReadOnlyList<string> arguments, Func<string, string?> readEnvironmentVariable, IDataFileReader fileReader)
    {
        if (readEnvironmentVariable(ExtensionSwitch.Variable) == "0")
        {
            return arguments;
        }

        try
        {
            return ArgumentExpansion.Expand(arguments, ExtensionArgumentExpanderCatalogue.Entries, new ArgumentExpansionContext(readEnvironmentVariable, path => fileReader.TryReadFile(path, out byte[] contents) ? contents : null));
        }
        catch (ArgumentExpansionException failure)
        {
            throw new CurlException((CurlCode)(int)failure.ExitCode, failure.Message);
        }
    }

    private static CurlRequest RequestOf(CommandLineOptions group, string url)
    {
        List<KeyValuePair<string, string>> headers = [];
        List<string> emptyHeaders = [];
        List<string> removedHeaders = [];
        foreach (string line in group.Headers)
        {
            SortHeader(line, headers, emptyHeaders, removedHeaders);
        }

        return new CurlRequest(MethodOf(group), url)
        {
            Headers = headers,
            EmptyHeaders = emptyHeaders,
            RemovedHeaders = removedHeaders,
            Body = BodyOf(group),
            Http = group.Cookies.Count == 0 ? null : new CurlHttpOptions { Cookie = string.Join("; ", group.Cookies.Select(cookie => cookie.Value)) },
        };
    }

    /// <summary>Files a header line as the engine reads it: <c>Name: value</c> sends it, <c>Name:</c> removes it, <c>Name;</c> sends it empty.</summary>
    private static void SortHeader(string line, List<KeyValuePair<string, string>> headers, List<string> emptyHeaders, List<string> removedHeaders)
    {
        int colon = line.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            emptyHeaders.Add(line.TrimEnd(';'));
            return;
        }

        string value = line[(colon + 1)..].Trim();
        if (value.Length == 0)
        {
            removedHeaders.Add(line[..colon]);
            return;
        }

        headers.Add(new(line[..colon], value));
    }

    private static HttpMethod MethodOf(CommandLineOptions group)
    {
        if (group.RequestMethod is not null)
        {
            return new HttpMethod(group.RequestMethod);
        }

        if (group.HttpMethodSelected == SelectedHttpMethod.Head)
        {
            return HttpMethod.Head;
        }

        return BodyOf(group) is null ? HttpMethod.Get : HttpMethod.Post;
    }

    private static CurlContent? BodyOf(CommandLineOptions group)
    {
        if (group.FormParts.Count > 0)
        {
            return new CurlMultipartContent(group.FormParts.Select(part => CurlMimePart.Text(part.Name, part.Content)));
        }

        return group.PostData is { } data ? CurlContent.FromBytes(data) : null;
    }
}
