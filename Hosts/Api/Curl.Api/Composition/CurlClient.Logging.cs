namespace Curl.Api;

public sealed partial class CurlClient
{
    /// <summary>The client's diagnostic log (ADR-1631), which <see cref="DisposeAsync"/> closes; <see langword="null"/> for a client built over an engine of the caller's.</summary>
    internal ClientDiagnosticLog? DiagnosticLog { get; init; }

    /// <summary>
    /// Whether <see cref="CurlClientOptions.LogFile"/> could not be opened, so the client writes no diagnostic log.
    /// The command line says so with a warning on standard error and carries on; a client carries on and says so here.
    /// </summary>
    public bool LogFileOpenFailed => DiagnosticLog?.FileOpenFailed ?? false;

    private ValueTask DisposeDiagnosticLogAsync() => DiagnosticLog?.DisposeAsync() ?? ValueTask.CompletedTask;
}
