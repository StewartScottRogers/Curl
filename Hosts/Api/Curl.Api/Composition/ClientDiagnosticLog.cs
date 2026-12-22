using System.Text;
using Curl.Core.FileSystem;
using Curl.Output;
using Curl.Protocol.Abstractions;

namespace Curl.Api;

/// <summary>
/// The diagnostic log of one <see cref="CurlClient"/> (ADR-1631), opened from <see cref="CurlClientOptions.LogLevel"/> and
/// <see cref="CurlClientOptions.LogFile"/> as <c>Curl.Console</c>'s run log is opened from <c>--log-level</c> and
/// <c>--log-file</c> (ADR-0222): <see cref="NoDiagnosticLog.Instance"/> at <c>none</c> with no file created, otherwise
/// a <see cref="DiagnosticLogWriter"/> over standard error or over the file, created or truncated and written as UTF-8
/// without a byte order mark. Disposing it closes the file.
/// </summary>
internal sealed class ClientDiagnosticLog : IAsyncDisposable
{
    /// <summary>The mode a newly created log file receives on a POSIX system, before the umask: <c>0600</c>, as the command line's (ADR-1595).</summary>
    private const UnixFileMode LogFileCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly StreamWriter? _file;

    private ClientDiagnosticLog(IDiagnosticLog log, StreamWriter? file, bool fileOpenFailed)
    {
        Log = log;
        _file = file;
        FileOpenFailed = fileOpenFailed;
    }

    /// <summary>The log every component of the client's transfers writes to.</summary>
    internal IDiagnosticLog Log { get; }

    /// <summary>Whether the log file could not be opened, so <see cref="Log"/> is <see cref="NoDiagnosticLog.Instance"/>.</summary>
    internal bool FileOpenFailed { get; }

    /// <summary>Opens the log.</summary>
    /// <param name="level">The client's <see cref="CurlClientOptions.LogLevel"/>.</param>
    /// <param name="logFile">The client's <see cref="CurlClientOptions.LogFile"/>.</param>
    /// <param name="timeProvider">The clock each line's timestamp reads.</param>
    /// <param name="standardError">Gives the writer lines go to when there is no file, asked for only then.</param>
    /// <param name="restrictToOwner">Restricts the opened log file, which may have existed with a wider mode (ADR-1705); <see cref="OwnerOnlyFile.RestrictToOwner(Stream)"/> when <see langword="null"/>.</param>
    /// <returns>The log.</returns>
    internal static ClientDiagnosticLog Open(CurlLogLevel? level, string? logFile, TimeProvider timeProvider, Func<TextWriter> standardError, Action<Stream>? restrictToOwner = null)
    {
        DiagnosticLogLevel effective = (DiagnosticLogLevel)(level ?? (logFile is null ? CurlLogLevel.None : CurlLogLevel.Info));
        if (effective == DiagnosticLogLevel.None)
        {
            return new(NoDiagnosticLog.Instance, null, fileOpenFailed: false);
        }

        return logFile is null
            ? new(new DiagnosticLogWriter(standardError(), effective, timeProvider, Environment.NewLine), null, fileOpenFailed: false)
            : OpenOverFile(logFile, effective, timeProvider, restrictToOwner);
    }

    /// <summary>Opens the log over <paramref name="logFile"/>, restricted to its owner before a line is written.</summary>
    private static ClientDiagnosticLog OpenOverFile(string logFile, DiagnosticLogLevel level, TimeProvider timeProvider, Action<Stream>? restrictToOwner)
    {
        // The physical file system answers with an already completed task, so this never waits.
        FileOpenResult opened = new PhysicalFileSystem()
            .OpenForWriteAsync(logFile, FileWriteMode.Truncate, LogFileCreateMode, CancellationToken.None)
            .AsTask()
            .GetAwaiter()
            .GetResult();
        if (opened.Content is not { } stream)
        {
            return new(NoDiagnosticLog.Instance, null, fileOpenFailed: true);
        }

        (restrictToOwner ?? OwnerOnlyFile.RestrictToOwner)(stream);
        StreamWriter file = new(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return new(new DiagnosticLogWriter(file, level, timeProvider, Environment.NewLine), file, fileOpenFailed: false);
    }

    /// <summary>Closes the log file, if one is open.</summary>
    /// <returns>A task that completes when the file is closed.</returns>
    public ValueTask DisposeAsync() => _file?.DisposeAsync() ?? ValueTask.CompletedTask;
}
