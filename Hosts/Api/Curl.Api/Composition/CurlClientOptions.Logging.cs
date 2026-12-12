namespace Curl.Api;

public sealed partial record CurlClientOptions
{
    /// <summary>
    /// The level of Curl's own diagnostic log (<c>--log-level</c>, ADR-0222, ADR-1631), written by
    /// <see cref="CurlClient.Create(CurlClientOptions)"/>'s clients: the same lines, in the same format, that
    /// <c>curl --log-level</c> writes - <c>[&lt;UTC time&gt;] [&lt;level&gt;] [&lt;component&gt;] &lt;message&gt;</c> - to
    /// <see cref="LogFile"/>, else to standard error. <see langword="null"/> (the default) is <c>--log-level</c> not given:
    /// <see cref="CurlLogLevel.Info"/> when <see cref="LogFile"/> is set, otherwise <see cref="CurlLogLevel.None"/>.
    /// A client built with <c>new CurlClient(engine)</c> has no log: its engine is the caller's.
    /// </summary>
    /// <example><code>await using CurlClient client = CurlClient.Create(new CurlClientOptions { LogLevel = CurlLogLevel.Verbose, LogFile = "curl.log" });</code></example>
    public CurlLogLevel? LogLevel { get; init; }

    /// <summary>
    /// <c>--log-file</c>: the file Curl's own diagnostic log is written to (<see cref="LogLevel"/>), created or truncated by
    /// <see cref="CurlClient.Create(CurlClientOptions)"/> as UTF-8 without a byte order mark (mode <c>0600</c> where the
    /// system has modes) and closed when the client is disposed. A file that cannot be opened is not an error, as on the
    /// command line: the client logs nothing and <see cref="CurlClient.LogFileOpenFailed"/> is <see langword="true"/>.
    /// <see langword="null"/> (the default) logs to standard error. No file is created at <see cref="CurlLogLevel.None"/>.
    /// </summary>
    public string? LogFile { get; init; }
}
