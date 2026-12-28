using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// --libcurl: recording each transfer's options and writing the C source.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Notes a transfer for the <c>--libcurl</c> source file, in the order the transfers start; nothing
    /// without <c>--libcurl</c>. curl 8.24.0's tool sets the known-hosts file for every scheme (STD-564).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="givenUrl">The URL as the glob expanded it, before any scheme is guessed.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    private void RecordLibcurlTransfer(CommandLineOptions options, string givenUrl, string? uploadFile)
    {
        if (options.LibcurlFile is null)
        {
            return;
        }

        string? knownHostsFile = LibcurlKnownHostsFileOf(options);
        lock (libcurlTransfers)
        {
            // A transfer of an abandoned -Z first batch that is performed after all keeps the place it was noted in.
            int index = Running.LibcurlTransferIndex ?? libcurlTransfers.Count;
            Running.LibcurlTransferIndex = index;
            // Nothing of it is written until its URL, remote name and ETag files pass their checks.
            LibcurlTransfer entry = new(options, givenUrl) { UploadFile = uploadFile, SshKnownHostsFile = knownHostsFile, HttpSignatureKeyFileText = LibcurlHttpSignatureKeyFileTextOf(options), SetupFailure = LibcurlSetupFailure.BeforeAnyOption };
            libcurlTransfers.RemoveRange(index, Math.Min(1, libcurlTransfers.Count - index));
            libcurlTransfers.Insert(index, entry);
        }
    }

    /// <summary>
    /// Adds to the <c>--libcurl</c> source a transfer refused while its options are set, before it runs: the source
    /// stops where setting it fails. Nothing without <c>--libcurl</c>.
    /// </summary>
    private void RecordRefusedLibcurlTransfer(CommandLineOptions options, string givenUrl)
    {
        if (options.LibcurlFile is null)
        {
            return;
        }

        lock (libcurlTransfers)
        {
            libcurlTransfers.Add(new(options, givenUrl) { SshKnownHostsFile = LibcurlKnownHostsFileOf(options), HttpSignatureKeyFileText = LibcurlHttpSignatureKeyFileTextOf(options) });
        }
    }

    /// <summary>The key read from the file <c>--httpsig-key @file</c> names, or <see langword="null" />.</summary>
    private static string? LibcurlHttpSignatureKeyFileTextOf(CommandLineOptions options) =>
        options.HttpSignatureKey is ['@', ..] ? HttpSignatureSetup.Of(EasyOptionsFromCommandLine.AuthenticationOf(options)).Settings?.Key : null;

    /// <summary>
    /// The known-hosts file curl 8.24.0's tool sets: none with <c>-k</c>; else the one named or one found; else
    /// the default path, and that only when no host key hash was given (BL-7503).
    /// </summary>
    private string? LibcurlKnownHostsFileOf(CommandLineOptions options)
    {
        if (options.Insecure)
        {
            return null;
        }

        bool hasHostKeyHash = options.SshHostPublicKeyMd5 is not null || options.SshHostPublicKeySha256 is not null;
        return options.SshKnownHostsFile ?? KnownHostsSearch.Find(ReadDataFile) ?? (hasHostKeyHash ? null : KnownHostsSearch.DefaultPath);
    }

    /// <summary>
    /// Ends the running transfer before libcurl is set up for it: it writes none of the files curl writes at
    /// cleanup, and nothing in the <c>--libcurl</c> source.
    /// </summary>
    private void EndBeforeLibcurlIsSetUp()
    {
        Running.EndedBeforeLibcurlWasSetUp = true;
        NoteLibcurlSetupFailure(LibcurlSetupFailure.BeforeAnyOption);
    }

    /// <summary>Notes in the transfer's <c>--libcurl</c> entry where setting it up failed, or that it did not.</summary>
    /// <param name="failure">Where the setup failed.</param>
    private void NoteLibcurlSetupFailure(LibcurlSetupFailure failure) =>
        UpdateLibcurlTransfer(entry => entry with { SetupFailure = failure });

    /// <summary>
    /// Notes what the transfer learnt about its files and setup in its <c>--libcurl</c> entry; nothing without
    /// <c>--libcurl</c>.
    /// </summary>
    /// <param name="change">Makes the entry with the new facts from the old one.</param>
    private void UpdateLibcurlTransfer(Func<LibcurlTransfer, LibcurlTransfer> change)
    {
        if (Running.LibcurlTransferIndex is not { } index)
        {
            return;
        }

        lock (libcurlTransfers)
        {
            libcurlTransfers[index] = change(libcurlTransfers[index]);
        }
    }

    /// <summary>
    /// Writes the <c>--libcurl</c> source file once the transfers are done, as curl 8.21.0 does whether
    /// they succeeded or not (<see cref="LibcurlSourceCode" />): <c>-</c> to standard output with
    /// <c>\r\n</c> line ends on Windows while standard output is in text mode (CGR-178, BL-3707), and a file in text mode, so with <c>\r\n</c> on Windows. A file that cannot
    /// be opened gets curl's warning, unless <c>-s</c> was given (measured 2026-10-01, BL-652 Notes).
    /// </summary>
    /// <param name="options">The first option group; <c>--libcurl</c> is global.</param>
    /// <returns>A task that completes when the file is written.</returns>
    private async Task WriteLibcurlSourceAsync(CommandLineOptions options)
    {
        if (options.LibcurlFile is not { } file)
        {
            return;
        }

        string source = LibcurlSourceCode.Generate(libcurlTransfers);
        if (file == "-")
        {
            WriteFailureIgnoringStream output = new(GatedStandardOutput);
            await output.WriteAsync(LibcurlSourceBytes(source, runsOnWindows && !standardOutputSwitchedToBinary)).ConfigureAwait(false);
            await output.FlushAsync().ConfigureAwait(false);
            return;
        }

        FileOpenResult opened = await fileSystem
            .OpenForWriteAsync(file, FileWriteMode.Truncate, DeferredOutputFileStream.CreateMode, CancellationToken.None)
            .ConfigureAwait(false);
        if (opened.Content is not { } content)
        {
            await (options.Silent ? Task.CompletedTask : WriteErrorLineAsync($"Warning: Failed to open {file} to write libcurl code")).ConfigureAwait(false);
            return;
        }

        // curl 8.24.0 says nothing about a file it cannot write, such as a locked one or /dev/full, and keeps the transfer's
        // exit code (measured, BL-7194).
        try
        {
            await using (content.ConfigureAwait(false))
            {
                await content.WriteAsync(LibcurlSourceBytes(source, runsOnWindows)).ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
        }
    }

    /// <summary>
    /// Writes the <c>--libcurl</c> file of a command line with no URL, which curl 8.24.0 writes, with no transfer in
    /// it, after it says so (measured, BL-7503); nothing after any other refusal.
    /// </summary>
    private Task WriteLibcurlSourceOfNoUrlRefusalAsync(CommandLineRefusal refusal, CommandLineOptions optionsRead) =>
        refusal.IsNoUrlSpecified ? WriteLibcurlSourceAsync(optionsRead) : Task.CompletedTask;

    /// <summary>The <c>--libcurl</c> source as UTF-8, with <c>\r\n</c> line ends when the output is in text mode on Windows.</summary>
    /// <param name="source">The generated source, with <c>\n</c> line ends.</param>
    /// <param name="textMode">Whether the output turns each line feed into a carriage return and line feed.</param>
    /// <returns>The bytes to write.</returns>
    private static byte[] LibcurlSourceBytes(string source, bool textMode) =>
        Encoding.UTF8.GetBytes(textMode ? source.Replace("\n", "\r\n", StringComparison.Ordinal) : source);
}
