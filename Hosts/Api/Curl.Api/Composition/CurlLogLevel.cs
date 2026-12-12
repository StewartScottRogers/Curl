namespace Curl.Api;

/// <summary>
/// How much of Curl's own diagnostic log (<c>--log-level</c>, ADR-0222) a client writes: each level includes the
/// ones above it. The log is Curl's, not <c>curl -v</c>'s: <see cref="CurlRequest.Debug"/> takes the <c>-v</c> trace.
/// The names and numbers are those of the command line's <c>none</c>, <c>error</c>, <c>warning</c>, <c>info</c> and <c>verbose</c>.
/// </summary>
public enum CurlLogLevel
{
    /// <summary>Nothing is logged and no log file is created.</summary>
    None = 0,

    /// <summary>Failures only.</summary>
    Error = 1,

    /// <summary>Failures and warnings.</summary>
    Warning = 2,

    /// <summary>Failures, warnings and what each component decided; what <see cref="CurlClientOptions.LogFile"/> alone gives.</summary>
    Info = 3,

    /// <summary>Everything the components log.</summary>
    Verbose = 4,
}
