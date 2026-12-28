using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Arguments;

namespace Curl.Extension.HttpFile;

/// <summary>
/// Expands <c>--http-file &lt;file&gt;</c> into the curl arguments of every request in the .http file, one
/// <c>--next</c> group each (ADR-1040, ADR-1073). A <c>--http-env &lt;name&gt;</c> in the same group first sets the
/// variables of that environment in <c>http-client.env.json</c> beside the file. A relative file that a <c>&lt;</c> or
/// <c>&lt;@</c> body line names is read from the .http file's folder, not the current one (ADR-1881).
/// </summary>
public sealed class HttpFileArgumentExpander : ITrailingArgumentExpander
{
    private const string Next = "--next";

    /// <inheritdoc />
    public ExtensionOption Option => HttpFileOptions.File;

    /// <inheritdoc />
    public IReadOnlyList<ExtensionOption> CompanionOptions { get; } = [HttpFileOptions.Environment];

    /// <inheritdoc />
    public bool ClaimsPositionalArgument(string argument) => false;

    /// <inheritdoc />
    public IReadOnlyList<string> ArgumentsFor(ClaimedArguments claimed, ArgumentExpansionContext context)
    {
        ArgumentNullException.ThrowIfNull(claimed);
        ArgumentNullException.ThrowIfNull(context);
        byte[] bytes = context.ReadFile(claimed.Value) ?? throw new ArgumentExpansionException($"--http-file cannot read '{claimed.Value}'", CurlExitCode.FailedInit);
        HttpFileVariables variables = new(context.ReadEnvironmentVariable);
        foreach (CompanionOptionValue environment in claimed.CompanionValues)
        {
            HttpFileEnvironment.Load(HttpFileEnvironment.PathBeside(claimed.Value), environment.Value, context, variables);
        }

        IReadOnlyList<HttpFileRequest> requests = HttpFileParser.Parse(Encoding.UTF8.GetString(bytes).TrimStart('﻿'), variables, path => context.ReadFile(HttpFilePaths.Beside(claimed.Value, path)), claimed.Value);
        if (requests.Count == 0)
        {
            throw new ArgumentExpansionException($"http-file: no request in {claimed.Value}", CurlExitCode.FailedInit);
        }

        List<string> arguments = [];
        foreach (HttpFileRequest request in requests)
        {
            if (arguments.Count > 0)
            {
                arguments.Add(Next);
            }

            arguments.AddRange(WithBodyFileBeside(claimed.Value, request).Arguments());
        }

        return arguments;
    }

    private static HttpFileRequest WithBodyFileBeside(string httpFilePath, HttpFileRequest request) =>
        request.BodyFile is null ? request : request with { BodyFile = HttpFilePaths.Beside(httpFilePath, request.BodyFile) };
}
