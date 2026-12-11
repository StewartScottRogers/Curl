using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// BL-6698 (STD-374): the runner checks that a file option's path exists the way curl's <c>stat()</c> does, so a
/// dangling symbolic link or a link loop is "does not exist" and exits 2, not accepted.
/// </summary>
[TestClass]
public sealed class Bl6698LinkedFileOptionTests
{
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task RunAsync_CacertNamingADanglingLink_ExitsTwoNamingTheFile()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string link = Path.Combine(folder, "dangle.pem");
            File.CreateSymbolicLink(link, Path.Combine(folder, "nonexistent"));

            (int exitCode, string message) = await RunAsync("--cacert", link);

            Assert.AreEqual(2, exitCode, message);
            StringAssert.Contains(message, $"The file '{link}' provided to --cacert does not exist");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task RunAsync_CrlfileNamingALinkLoop_ExitsTwoNamingTheFile()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string first = Path.Combine(folder, "l1");
            string second = Path.Combine(folder, "l2");
            File.CreateSymbolicLink(first, second);
            File.CreateSymbolicLink(second, first);

            (int exitCode, string message) = await RunAsync("--crlfile", first);

            Assert.AreEqual(2, exitCode, message);
            StringAssert.Contains(message, $"The file '{first}' provided to --crlfile does not exist");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static async Task<(int ExitCode, string Message)> RunAsync(string option, string path)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        InMemoryFileSystem fileSystem = new();
        RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("https");

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http]), []),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                TerminalColumns.Default)
            .RunAsync([option, path, "https://127.0.0.1:1/"]);

        // The runner word-wraps each message at the terminal width, with a "curl: " prefix on every line; a long
        // temporary path (macOS's /var/folders/...) wraps inside the sentence, so unwrap before comparing.
        string wrapped = System.Text.Encoding.UTF8.GetString(standardError.ToArray());
        return (exitCode, wrapped.Replace("\ncurl: ", string.Empty, StringComparison.Ordinal));
    }
}
