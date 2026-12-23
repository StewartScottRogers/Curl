using System.Runtime.Versioning;
using System.Text;
using Curl.Core.FileSystem;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.CodeGeneration;

/// <summary>
/// The <c>--csharp</c> and <c>--powershell</c> transfer hook (ADR-1138). Before each transfer of its option group it
/// adds the transfer's request to those it has seen and writes every file again, so a command line with several URLs
/// gives one program sending them in order, as <c>--libcurl</c> does. A file it cannot write is reported on the
/// transfer's diagnostic log, as <c>--libcurl</c> warns, and the transfer runs unchanged.
/// </summary>
/// <param name="files">The files the options asked for.</param>
/// <param name="setsOwnerOnlyMode">Whether a file this hook creates gets the owner-only Unix mode <c>0600</c>, which throws on Windows.</param>
/// <param name="restrictToOwner">Restricts an opened file, which may have existed with a wider mode; <see cref="OwnerOnlyFile.RestrictToOwner(Stream)"/> when <see langword="null"/>.</param>
internal sealed class CodeGenerationTransferHook(IReadOnlyList<CodeFile> files, bool setsOwnerOnlyMode, Action<Stream>? restrictToOwner = null) : ITransferHook
{
    private readonly Action<Stream> _restrictToOwner = restrictToOwner ?? OwnerOnlyFile.RestrictToOwner;

    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly List<GeneratedRequest> requests = [];

    /// <summary>Initializes a new instance of the <see cref="CodeGenerationTransferHook"/> class; the files, new or existing, are owner-only (<c>0600</c>) wherever the platform has Unix modes (EXT-221).</summary>
    /// <param name="files">The files the options asked for.</param>
    public CodeGenerationTransferHook(IReadOnlyList<CodeFile> files)
        : this(files, !OperatingSystem.IsWindows())
    {
    }

    /// <summary>Gets the files the options asked for.</summary>
    internal IReadOnlyList<CodeFile> Files => files;

    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        if (context.Http?.RedirectsFollowed is not > 0)
        {
            requests.Add(GeneratedRequest.From(context));
            foreach (var file in files)
            {
                await WriteAsync(file, context).ConfigureAwait(false);
            }
        }

        return await next(context).ConfigureAwait(false);
    }

    /// <summary>The options a code file is opened with: created owner-only (<c>0600</c>) when the modes are set; the generated code carries <c>-u</c> and <c>-H</c> secrets (EXT-221).</summary>
    internal FileStreamOptions CreateOptions()
    {
#pragma warning disable CA1416 // Reached only when setsOwnerOnlyMode is true, which is never on Windows.
        return setsOwnerOnlyMode ? OwnerOnlyCreateOptions() : new() { Mode = FileMode.Create, Access = FileAccess.Write };
#pragma warning restore CA1416
    }

    [UnsupportedOSPlatform("windows")]
    private static FileStreamOptions OwnerOnlyCreateOptions() =>
        new() { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = OwnerReadWrite };

    private async Task WriteAsync(CodeFile file, ITransferContext context)
    {
        try
        {
            var bytes = new UTF8Encoding(false).GetBytes(file.Writer(requests));
            await using var stream = new FileStream(file.Path, CreateOptions());
            _restrictToOwner(stream);
            await stream.WriteAsync(bytes, context.CancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            context.DiagnosticLog.Write(DiagnosticLogLevel.Error, "code-generation", "Failed to open " + file.Path + " to write code");
        }
    }
}
