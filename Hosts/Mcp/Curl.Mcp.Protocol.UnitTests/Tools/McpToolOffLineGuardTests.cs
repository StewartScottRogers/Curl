namespace Curl.Mcp.Protocol.Tools;

[TestClass]
public sealed class McpToolOffLineGuardTests
{
    private string _temporary = string.Empty;

    private string Folder => Path.Combine(_temporary, "darkfactory");

    private string FailuresFile => Path.Combine(Folder, McpToolOffLineGuard.FailuresFileName);

    [TestInitialize]
    public void CreateTemporaryFolder() => _temporary = Directory.CreateTempSubdirectory("curl-mcp-guard-").FullName;

    [TestCleanup]
    public void DeleteTemporaryFolder() => Directory.Delete(_temporary, recursive: true);

    private static McpToolOffLineGuard Guard(string? folder, string serverVersion = "1.0", string client = "host 2.0", Action<string>? log = null)
    {
        McpToolOffLineGuard guard = new(folder, serverVersion, log ?? (_ => { }));
        guard.IdentifyClient(client);
        return guard;
    }

    private static void Fail(McpToolOffLineGuard guard, int times)
    {
        for (int time = 0; time < times; time++)
        {
            guard.RecordFailure();
        }
    }

    [TestMethod]
    public void OffLineText_NoSwitchAndNoFailures_IsNull() => Assert.IsNull(Guard(Folder).OffLineText);

    [TestMethod]
    public void OffLineText_SwitchFileExists_SaysWhichToolWhyAndHowToTurnItOnAndOff()
    {
        Directory.CreateDirectory(Folder);
        string switchFile = Path.Combine(Folder, McpToolOffLineGuard.SwitchFileName);
        File.WriteAllText(switchFile, string.Empty);

        string text = Guard(Folder).OffLineText!;

        StringAssert.StartsWith(text, $"Curl's MCP tools (curl-mcp) are off line: the switch file '{switchFile}' turns off all darkfactory tools.");
        StringAssert.Contains(text, "Your MCP client works as normal without them.");
        StringAssert.Contains(text, "dotnet tool update -g Surly.Curl.Mcp");
        StringAssert.Contains(text, "remove its entry from the client's MCP configuration");
    }

    [TestMethod]
    public void RecordFailure_BelowTheLimit_LeavesTheToolsOnAndTheThirdTakesThemOff()
    {
        McpToolOffLineGuard guard = Guard(Folder);

        Fail(guard, McpToolOffLineGuard.FailureLimit - 1);
        Assert.IsNull(guard.OffLineText);
        guard.RecordFailure();

        StringAssert.Contains(guard.OffLineText, "3 tool calls crashed or ran past their time limit.");
        StringAssert.Contains(guard.OffLineText, $"Delete '{FailuresFile}' to try again");
        CollectionAssert.AreEqual(new[] { "version=1", "server=1.0", "client=host 2.0", "failures=3" }, File.ReadAllLines(FailuresFile));
    }

    [TestMethod]
    public void OffLineText_AfterARestartWithTheSameVersions_IsStillOffUntilTheFileIsDeleted()
    {
        Fail(Guard(Folder), 3);
        McpToolOffLineGuard restarted = Guard(Folder);

        Assert.IsNotNull(restarted.OffLineText);
        File.Delete(FailuresFile);

        Assert.IsNull(restarted.OffLineText);
    }

    [TestMethod]
    [DataRow("1.1", "host 2.0")]
    [DataRow("1.0", "host 2.1")]
    public void OffLineText_ServerOrClientVersionChanged_IsOnAgainAndCountsAfresh(string serverVersion, string client)
    {
        Fail(Guard(Folder), 3);
        McpToolOffLineGuard changed = Guard(Folder, serverVersion, client);

        Assert.IsNull(changed.OffLineText);
        changed.RecordFailure();

        Assert.AreEqual("failures=1", File.ReadAllLines(FailuresFile)[3]);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("version=2\nserver=1.0\nclient=host 2.0\nfailures=3")]
    [DataRow("version=1\nserver=1.0\nclient=host 2.0\nfailures=many")]
    [DataRow("version=1\nserver=1.0\nclient=host 2.0\nfailures")]
    public void OffLineText_UnreadableCountFile_IsNull(string content)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FailuresFile, content);

        Assert.IsNull(Guard(Folder).OffLineText);
    }

    [TestMethod]
    public void IdentifyClient_NameWithALineBreak_IsKeptOnOneLine()
    {
        Fail(Guard(Folder, client: "two\nlines 1"), 3);

        Assert.IsNotNull(Guard(Folder, client: "two\nlines 1").OffLineText);
        Assert.AreEqual("client=two lines 1", File.ReadAllLines(FailuresFile)[2]);
    }

    [TestMethod]
    public void RecordFailure_NoFolder_CountsInMemoryAndSaysToRestart()
    {
        McpToolOffLineGuard guard = Guard(null);

        Fail(guard, 3);

        StringAssert.Contains(guard.OffLineText, "Restart the server to try again.");
    }

    [TestMethod]
    public void RecordFailure_FolderCannotBeCreated_IsLoggedAndNotThrown()
    {
        string blocked = Path.Combine(_temporary, "a-file");
        File.WriteAllText(blocked, string.Empty);
        List<string> logged = [];

        Guard(blocked, log: logged.Add).RecordFailure();

        Assert.HasCount(1, logged);
        StringAssert.StartsWith(logged[0], $"The failure count could not be written to '{blocked}': ");
    }

    [TestMethod]
    public void OffLineText_CountFileLockedByAnotherProcess_UsesTheCountInMemory()
    {
        McpToolOffLineGuard guard = Guard(Folder);
        Fail(guard, 3);
        using FileStream locked = new(FailuresFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.IsNotNull(guard.OffLineText);
    }

    [TestMethod]
    [DataRow("local", "home", "profile", "local|darkfactory")]
    [DataRow("", "home", "profile", "home|.local|share|darkfactory")]
    [DataRow(null, null, "profile", "profile|.local|share|darkfactory")]
    [DataRow(null, null, null, null)]
    public void FolderFromEnvironment_PrefersLocalAppDataThenHomeThenUserProfile(string? localAppData, string? home, string? userProfile, string? expected)
    {
        string? folder = McpToolOffLineGuard.FolderFromEnvironment(name => name switch
        {
            "LOCALAPPDATA" => localAppData,
            "HOME" => home,
            "USERPROFILE" => userProfile,
            _ => null,
        });

        Assert.AreEqual(expected is null ? null : Path.Combine(expected.Split('|')), folder);
    }
}
