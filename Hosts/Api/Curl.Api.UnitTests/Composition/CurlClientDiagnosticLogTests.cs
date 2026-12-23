using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

// BL-6733 (b): CurlClientOptions.LogLevel and LogFile drive the diagnostic log the console's --log-level and --log-file do (ADR-1631).
[TestClass]
public sealed class CurlClientDiagnosticLogTests
{
    private string _directory = "";

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "curl-api-log-" + Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "source.txt"), "hello");
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    private string LogPath => Path.Combine(_directory, "curl.log");

    private string SourceUrl => new Uri(Path.Combine(_directory, "source.txt")).AbsoluteUri;

    private static async Task ReadFileUrlAsync(CurlClient client, string url)
    {
        CurlResponse response = await client.SendAsync(new CurlRequest(HttpMethod.Get, url), CancellationToken.None);
        await response.Body.CopyToAsync(Stream.Null);
        await response.Body.DisposeAsync();
    }

    [TestMethod]
    public async Task Create_WithLogFileAlone_WritesInfoLinesToTheFileAsTheConsoleDoes()
    {
        await using (CurlClient client = CurlClient.Create(new CurlClientOptions { LogFile = LogPath }))
        {
            await ReadFileUrlAsync(client, SourceUrl);
        }

        string[] lines = File.ReadAllLines(LogPath);
        Assert.AreEqual(2, lines.Length);
        StringAssert.Matches(lines[0], new System.Text.RegularExpressions.Regex(@"^\[\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z\] \[info\] \[file\] opened .*source\.txt for reading: 5 bytes$"));
        StringAssert.Matches(lines[1], new System.Text.RegularExpressions.Regex(@"\] \[info\] \[file\] transfer done: 5 bytes in \d+ ms$"));
    }

    [TestMethod]
    public async Task Create_WithErrorLevelAndLogFile_CreatesTheFileAndWritesNoInfoLine()
    {
        await using (CurlClient client = CurlClient.Create(new CurlClientOptions { LogLevel = CurlLogLevel.Error, LogFile = LogPath }))
        {
            await ReadFileUrlAsync(client, SourceUrl);
        }

        Assert.AreEqual(string.Empty, File.ReadAllText(LogPath));
    }

    [TestMethod]
    public async Task Create_WithNoneLevelAndLogFile_CreatesNoFile()
    {
        await using (CurlClient client = CurlClient.Create(new CurlClientOptions { LogLevel = CurlLogLevel.None, LogFile = LogPath }))
        {
            await ReadFileUrlAsync(client, SourceUrl);
            Assert.IsFalse(client.LogFileOpenFailed);
        }

        Assert.IsFalse(File.Exists(LogPath));
    }

    [TestMethod]
    public async Task Create_WithoutLoggingOptions_LogsNothingAndReportsNoFailure()
    {
        await using CurlClient client = CurlClient.Create(new CurlClientOptions());

        await ReadFileUrlAsync(client, SourceUrl);

        Assert.IsFalse(client.LogFileOpenFailed);
    }

    [TestMethod]
    public async Task Create_WithALogFileThatCannotBeOpened_RunsTheTransferWithoutALogAndSaysSo()
    {
        string unopenable = Path.Combine(_directory, "missing-directory", "curl.log");
        await using CurlClient client = CurlClient.Create(new CurlClientOptions { LogLevel = CurlLogLevel.Verbose, LogFile = unopenable });

        await ReadFileUrlAsync(client, SourceUrl);

        Assert.IsTrue(client.LogFileOpenFailed);
        Assert.IsFalse(File.Exists(unopenable));
    }

    [TestMethod]
    public async Task Create_WithALevelAndNoFile_WritesToStandardError()
    {
        StringWriter standardError = new();
        ClientDiagnosticLog log = ClientDiagnosticLog.Open(CurlLogLevel.Verbose, null, TimeProvider.System, () => standardError);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], ExtensionHookActivation.Registered, log);

        await ReadFileUrlAsync(client, SourceUrl);

        StringAssert.Contains(standardError.ToString(), "[info] [file] opened ");
    }

    [TestMethod]
    public async Task Create_WithALevelAndNoFile_WritesToTheProcessesStandardError()
    {
        TextWriter original = Console.Error;
        StringWriter standardError = new();
        Console.SetError(standardError);
        try
        {
            await using CurlClient client = CurlClient.Create(new CurlClientOptions { LogLevel = CurlLogLevel.Info });

            await ReadFileUrlAsync(client, SourceUrl);
        }
        finally
        {
            Console.SetError(original);
        }

        StringAssert.Contains(standardError.ToString(), "[info] [file] transfer done: 5 bytes in ");
    }

    [TestMethod]
    public async Task Create_WithCurlExtensionsZeroAndALogFile_StillWritesTheLog()
    {
        ClientDiagnosticLog log = ClientDiagnosticLog.Open(null, LogPath, TimeProvider.System, () => TextWriter.Null);
        await using (CurlClient client = CurlClient.Create(new CurlClientOptions(), name => name == "CURL_EXTENSIONS" ? "0" : null, _ => [], ExtensionHookActivation.Registered, log))
        {
            await ReadFileUrlAsync(client, SourceUrl);
        }

        StringAssert.Contains(File.ReadAllText(LogPath), "[info] [file] opened ");
    }

    [TestMethod]
    public async Task Open_WithALogFile_RestrictsTheOpenedFileToItsOwner_Ext221()
    {
        List<string> restricted = [];

        await using ClientDiagnosticLog log = ClientDiagnosticLog.Open(
            CurlLogLevel.Info, LogPath, TimeProvider.System, () => TextWriter.Null, stream => restricted.Add(((FileStream)stream).Name));

        CollectionAssert.AreEqual(new[] { Path.GetFullPath(LogPath) }, restricted);
    }

    [TestMethod]
    public void LogLevel_NamesAndNumbers_AreTheDiagnosticLogLevels()
    {
        foreach (CurlLogLevel level in Enum.GetValues<CurlLogLevel>())
        {
            Assert.AreEqual(Enum.GetName((DiagnosticLogLevel)(int)level), level.ToString());
        }

        Assert.AreEqual(Enum.GetValues<DiagnosticLogLevel>().Length, Enum.GetValues<CurlLogLevel>().Length);
    }

    [TestMethod]
    public async Task NewClientOverACallersEngine_HasNoLogFileFailure()
    {
        await using CurlClient client = new(new Curl.Engine.ManagedCurlEngine());

        Assert.IsFalse(client.LogFileOpenFailed);
    }
}
