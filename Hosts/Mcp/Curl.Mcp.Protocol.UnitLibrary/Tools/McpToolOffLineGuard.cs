using System.Globalization;

namespace Curl.Mcp.Protocol.Tools;

/// <summary>
/// Takes the tools off line in two cases (ADR-2073): the switch file <c>tools-off</c> exists in the switch
/// folder, or <see cref="FailureLimit" /> tool calls have crashed or run past their time limit. The count is
/// kept in a file beside the switch, so a restart does not clear it; a different server or client version
/// does, as does deleting the file.
/// </summary>
public sealed class McpToolOffLineGuard : IMcpToolCallGuard
{
    /// <summary>The failed calls after which the tools stay off line.</summary>
    public const int FailureLimit = 3;

    /// <summary>The name of the switch file that turns every darkfactory tool off.</summary>
    public const string SwitchFileName = "tools-off";

    /// <summary>The name of the file holding this server's failure count.</summary>
    public const string FailuresFileName = "curl-mcp-failures";

    private const string FileVersion = "1";

    private readonly string? _folder;

    private readonly string _serverVersion;

    private readonly Action<string> _logFailure;

    private readonly Lock _lock = new();

    private string _client = string.Empty;

    private int _failuresInMemory;

    /// <summary>Initializes a new instance of the <see cref="McpToolOffLineGuard" /> class.</summary>
    /// <param name="folder">The folder of the switch file and the failure count; <see langword="null" /> for none, so there is no switch and the count is kept in memory.</param>
    /// <param name="serverVersion">The server's version; a count another version recorded is ignored.</param>
    /// <param name="logFailure">Receives one line when the failure count cannot be written.</param>
    public McpToolOffLineGuard(string? folder, string serverVersion, Action<string> logFailure)
    {
        ArgumentNullException.ThrowIfNull(serverVersion);
        ArgumentNullException.ThrowIfNull(logFailure);
        _folder = folder;
        _serverVersion = serverVersion;
        _logFailure = logFailure;
    }

    /// <inheritdoc />
    public string? OffLineText
    {
        get
        {
            if (_folder is not null && File.Exists(Path.Combine(_folder, SwitchFileName)))
            {
                return Describe($"the switch file '{Path.Combine(_folder, SwitchFileName)}' turns off all darkfactory tools. Delete it to turn them on again.");
            }

            lock (_lock)
            {
                return ReadFailures() < FailureLimit ? null : Describe(FailureReason());
            }
        }
    }

    /// <summary>
    /// The switch folder: <c>darkfactory</c> under <c>LOCALAPPDATA</c>, or without it under <c>.local/share</c>
    /// in <c>HOME</c> or <c>USERPROFILE</c>; <see langword="null" /> when none of the three is set.
    /// </summary>
    /// <param name="readEnvironmentVariable">Reads an environment variable, <see langword="null" /> when it is unset.</param>
    /// <returns>The folder, which need not exist.</returns>
    public static string? FolderFromEnvironment(Func<string, string?> readEnvironmentVariable)
    {
        ArgumentNullException.ThrowIfNull(readEnvironmentVariable);
        if (NonEmpty(readEnvironmentVariable("LOCALAPPDATA")) is { } localAppData)
        {
            return Path.Combine(localAppData, "darkfactory");
        }

        string? home = NonEmpty(readEnvironmentVariable("HOME")) ?? NonEmpty(readEnvironmentVariable("USERPROFILE"));
        return home is null ? null : Path.Combine(home, ".local", "share", "darkfactory");
    }

    /// <inheritdoc />
    public void IdentifyClient(string client)
    {
        ArgumentNullException.ThrowIfNull(client);
        lock (_lock)
        {
            // One line of the count file holds the client, so it must not break the line.
            _client = client.ReplaceLineEndings(" ");
        }
    }

    /// <inheritdoc />
    public void RecordFailure()
    {
        lock (_lock)
        {
            _failuresInMemory = ReadFailures() + 1;
            if (_folder is not null)
            {
                WriteFailures(_folder);
            }
        }
    }

    private static string? NonEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static string Describe(string reason) =>
        $"Curl's MCP tools (curl-mcp) are off line: {reason} Your MCP client works as normal without them. "
        + "To update, run `dnx Surly.Curl.Mcp@<version>` or `dotnet tool update -g Surly.Curl.Mcp`; to turn this server off, remove its entry from the client's MCP configuration.";

    private string FailureReason()
    {
        string reason = $"{FailureLimit} tool calls crashed or ran past their time limit.";
        return _folder is null
            ? reason + " Restart the server to try again."
            : reason + $" Delete '{Path.Combine(_folder, FailuresFileName)}' to try again; a new server or client version does the same.";
    }

    // The larger of the count in memory and the file's, so an unwritable file still counts and a reset of the file clears both.
    private int ReadFailures()
    {
        if (_folder is null)
        {
            return _failuresInMemory;
        }

        string path = Path.Combine(_folder, FailuresFileName);
        if (!File.Exists(path))
        {
            return 0;
        }

        try
        {
            return CountIn(File.ReadAllLines(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return _failuresInMemory;
        }
    }

    private int CountIn(string[] lines)
    {
        bool isOurs = lines is [_, _, _, _]
            && lines[0] == "version=" + FileVersion
            && lines[1] == "server=" + _serverVersion
            && lines[2] == "client=" + _client;
        return isOurs && int.TryParse(lines[3].AsSpan(lines[3].IndexOf('=') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int failures)
            ? failures
            : 0;
    }

    private void WriteFailures(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(
                Path.Combine(folder, FailuresFileName),
                ["version=" + FileVersion, "server=" + _serverVersion, "client=" + _client, "failures=" + _failuresInMemory.ToString(CultureInfo.InvariantCulture)]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logFailure($"The failure count could not be written to '{folder}': {exception.Message}");
        }
    }
}
