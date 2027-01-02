using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Curl.Extension.Abstractions.Programs;

namespace Curl.Extended.Protocol.McpClient.Stdio;

/// <summary>
/// Starts the MCP server with <see cref="Process"/>: standard input and output redirected, and standard
/// error left on the client's own standard error, where the server's log belongs ("Base Protocol &gt;
/// Transports &gt; stdio"), unless the client asks for it piped to send it where <c>--stderr</c> points.
/// A server named without a path is found in the <c>PATH</c> directories only, never the current directory (ADR-2052).
/// </summary>
/// <remarks>
/// Every line starts or drives a real process, so per ADR-0083 and ADR-1031 the type is left out of
/// the fast-run coverage measure; everything above the seam is unit tested with in-memory streams.
/// </remarks>
[ExcludeFromCodeCoverage(Justification = "ADR-1031: a thin System.Diagnostics.Process adapter.")]
public sealed class McpServerProcessStarter : IMcpServerProcessStarter
{
    private readonly ProgramPathSearch programs;

    /// <summary>Creates the starter over this process's <c>PATH</c>.</summary>
    public McpServerProcessStarter()
        : this(ProgramPathSearch.OfThisProcess())
    {
    }

    /// <summary>Creates the starter over <paramref name="programs"/>.</summary>
    /// <param name="programs">Finds the server named without a path.</param>
    internal McpServerProcessStarter(ProgramPathSearch programs) => this.programs = programs;

    /// <inheritdoc/>
    public IMcpServerProcess Start(string command, IReadOnlyList<string> arguments, bool pipesStandardError)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(arguments);
        var startInfo = FindStartInfo(command, arguments, pipesStandardError);
        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"The MCP server '{command}' did not start.");
        return new SystemMcpServerProcess(process);
    }

    /// <summary>Builds the start info of the program <paramref name="command"/> names, by its full path: a bare name would be looked for in the current directory first.</summary>
    /// <exception cref="InvalidOperationException">No <c>PATH</c> directory holds the server, or it is a batch file and an argument is unsafe for cmd.exe.</exception>
    internal ProcessStartInfo FindStartInfo(string command, IReadOnlyList<string> arguments, bool pipesStandardError)
    {
        var program = programs.Find(command) ?? throw new InvalidOperationException("no directory in PATH holds a program of that name");
        McpBatchArgumentRefusal.RefuseUnsafeArguments(program, arguments);
        return BuildStartInfo(program, arguments, pipesStandardError);
    }

    /// <summary>Builds the start info: no shell (the streams cannot be redirected through one), input and output redirected, error only when <paramref name="pipesStandardError"/>.</summary>
    internal static ProcessStartInfo BuildStartInfo(string command, IReadOnlyList<string> arguments, bool pipesStandardError)
    {
        var startInfo = new ProcessStartInfo(command)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = pipesStandardError,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };
        if (McpBatchArgumentRefusal.IsBatchFile(command))
        {
            // cmd.exe splits an unquoted argument at = , and ;, so every argument of a batch server is double-quoted
            // (the refusal has already kept " and % out of them).
            startInfo.Arguments = string.Join(' ', arguments.Select(argument => "\"" + argument + "\""));
            return startInfo;
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private sealed class SystemMcpServerProcess(Process process) : IMcpServerProcess
    {
        public Stream StandardInput => process.StandardInput.BaseStream;

        public Stream StandardOutput => process.StandardOutput.BaseStream;

        public Stream? StandardError => process.StartInfo.RedirectStandardError ? process.StandardError.BaseStream : null;

        public Task WaitForExitAsync(CancellationToken cancellationToken) =>
            process.WaitForExitAsync(cancellationToken);

        public void Kill() => process.Kill(entireProcessTree: true);

        public void Dispose() => process.Dispose();
    }
}
