namespace Curl.Extension.CodeGeneration.UnitTests;

[TestClass]
public sealed class CodeGenerationTransferHookTests
{
    private string directory = null!;

    [TestInitialize]
    public void CreateDirectory() => directory = Directory.CreateTempSubdirectory("codegen").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(directory, true);

    [TestMethod]
    public async Task ExecuteAsync_EachTransfer_WritesEveryRequestSoFarThenRunsTheTransferUnchanged()
    {
        var path = Path.Combine(directory, "out.cs");
        var hook = new CodeGenerationTransferHook([new CodeFile(path, CSharpProgram.For)]);
        var expected = new TransferResult(CurlExitCode.Ok, 4);
        ITransferContext? ran = null;
        var first = Context("http://h/one");

        var result = await hook.ExecuteAsync(first, context =>
        {
            ran = context;
            return ValueTask.FromResult(expected);
        });
        await hook.ExecuteAsync(Context("http://h/two"), _ => ValueTask.FromResult(expected));

        Assert.AreSame(expected, result);
        Assert.AreSame(first, ran);
        var program = await File.ReadAllTextAsync(path);
        Assert.IsLessThan(program.IndexOf("http://h/two", StringComparison.Ordinal), program.IndexOf("http://h/one", StringComparison.Ordinal));
    }

    // File.ReadAllTextAsync strips a byte order mark, so the bytes are read raw (AF-0598).
    [TestMethod]
    public async Task ExecuteAsync_WritesTheFile_AsUtf8WithoutAByteOrderMark()
    {
        var path = Path.Combine(directory, "out.ps1");
        var hook = new CodeGenerationTransferHook([new CodeFile(path, PowerShellScript.For)]);

        await hook.ExecuteAsync(Context("http://h/"), _ => ValueTask.FromResult(new TransferResult(CurlExitCode.Ok, 0)));

        var bytes = await File.ReadAllBytesAsync(path);
        var expected = new System.Text.UTF8Encoding(false).GetBytes(PowerShellScript.For([GeneratedRequest.From(Context("http://h/"))]));
        CollectionAssert.AreEqual(expected, bytes);
    }

    // curl --libcurl warns "Failed to open <file> to write libcurl code" and still runs the transfer.
    [TestMethod]
    public async Task ExecuteAsync_AFileItCannotWrite_LogsItAndStillRunsTheTransfer()
    {
        var log = new RecordingLog();
        var hook = new CodeGenerationTransferHook([new CodeFile(directory, PowerShellScript.For)]);
        var expected = new TransferResult(CurlExitCode.Ok, 0);

        var result = await hook.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("http://h/"), Output = Stream.Null, DiagnosticLog = log },
            _ => ValueTask.FromResult(expected));

        Assert.AreSame(expected, result);
        Assert.AreEqual("Failed to open " + directory + " to write code", log.Messages.Single());
    }

    [TestMethod]
    public void CreateOptions_WithoutOwnerOnlyMode_CreatesAWriteOnlyFile_Ext221()
    {
        var options = new CodeGenerationTransferHook([], setsOwnerOnlyMode: false).CreateOptions();

        Assert.AreEqual(FileMode.Create, options.Mode);
        Assert.AreEqual(FileAccess.Write, options.Access);
        Assert.IsNull(options.UnixCreateMode);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void CreateOptions_OwnerOnlyModeOnWindows_ReachesTheUnixFileMode_Ext221()
    {
        var hook = new CodeGenerationTransferHook([], setsOwnerOnlyMode: true);

        Assert.ThrowsExactly<PlatformNotSupportedException>(() => hook.CreateOptions());
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task ExecuteAsync_OffWindows_CreatesBothFiles0600_Ext221()
    {
        var csharp = Path.Combine(directory, "out.cs");
        var powershell = Path.Combine(directory, "out.ps1");
        var hook = new CodeGenerationTransferHook([new CodeFile(csharp, CSharpProgram.For), new CodeFile(powershell, PowerShellScript.For)]);

        await hook.ExecuteAsync(Context("http://h/"), _ => ValueTask.FromResult(new TransferResult(CurlExitCode.Ok, 0)));

        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(csharp));
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(powershell));
    }

    private static TransferContext Context(string url) => new() { Url = CurlUrl.Parse(url), Output = Stream.Null };

    [TestMethod]
    public async Task ExecuteAsync_CodeFilesAlreadyThere_RestrictsEachToItsOwnerBeforeWritingIt_Ext221()
    {
        var folder = Directory.CreateTempSubdirectory("curl-codegen-");
        try
        {
            var csharp = Path.Combine(folder.FullName, "a.cs");
            var powershell = Path.Combine(folder.FullName, "a.ps1");
            await File.WriteAllTextAsync(csharp, "old");
            await File.WriteAllTextAsync(powershell, "old");
            List<(string Name, long Length)> restricted = [];
            var hook = new CodeGenerationTransferHook(
                [new CodeFile(csharp, CSharpProgram.For), new CodeFile(powershell, PowerShellScript.For)],
                setsOwnerOnlyMode: false,
                stream => restricted.Add((((FileStream)stream).Name, stream.Length)));

            await hook.ExecuteAsync(Context("https://example.test/"), _ => ValueTask.FromResult(TransferResult.Success(0)));

            CollectionAssert.AreEqual(new[] { (csharp, 0L), (powershell, 0L) }, restricted);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private sealed class RecordingLog : IDiagnosticLog
    {
        public List<string> Messages { get; } = [];

        public bool IsEnabled(DiagnosticLogLevel level) => true;

        public void Write(DiagnosticLogLevel level, string component, string message) => Messages.Add(message);
    }
}
