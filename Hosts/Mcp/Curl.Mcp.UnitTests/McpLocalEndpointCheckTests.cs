namespace Curl.Mcp;

/// <summary>
/// Tests that <see cref="McpArgumentChecker" /> judges <c>--npipe</c>, <c>--unix-socket</c> and
/// <c>--abstract-unix-socket</c> by <c>CURL_MCP_SOCKETS</c>, never as files under <c>CURL_MCP_ROOT</c> (BL-6729, ADR-1626).
/// </summary>
[TestClass]
public sealed class McpLocalEndpointCheckTests
{
    private const string ProbePipe = @"\\.\pipe\surly-probe";

    private const string DockerPipe = @"\\.\pipe\docker_engine";

    private static readonly McpExtensionOption NpipeOption = new("npipe", true);

    private string root = string.Empty;

    [TestInitialize]
    public void CreateRoot()
    {
        root = Path.Combine(Path.GetTempPath(), "curl-mcp-endpoint-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }

    [TestCleanup]
    public void DeleteRoot() => Directory.Delete(root, recursive: true);

    [TestMethod]
    [DataRow("--npipe", ProbePipe)]
    [DataRow("--unix-socket", "/run/app.sock")]
    [DataRow("--abstract-unix-socket", "app-socket")]
    public void Check_ListedEndpoint_IsAllowed(string option, string endpoint)
    {
        McpArgumentChecker checker = CheckerAllowing(ProbePipe + Path.PathSeparator + "/run/app.sock" + Path.PathSeparator + "app-*");

        McpArgumentCheck check = checker.Check([option, endpoint, "http://localhost/hello.txt"]);

        Assert.IsTrue(check.IsAllowed, check.Reason);
    }

    [TestMethod]
    [DataRow("--npipe", DockerPipe)]
    [DataRow("--unix-socket", "/var/run/docker.sock")]
    [DataRow("--abstract-unix-socket", "docker")]
    public void Check_UnlistedEndpoint_IsRefusedNamingCurlMcpSockets(string option, string endpoint)
    {
        McpArgumentChecker checker = CheckerAllowing(ProbePipe);

        McpArgumentCheck check = checker.Check([option, endpoint, "http://localhost/"]);

        Assert.IsFalse(check.IsAllowed);
        Assert.AreEqual(option, check.Option);
        Assert.AreEqual(endpoint, check.Path);
        Assert.AreEqual(McpLocalEndpointAllowList.RefusalReason(option, endpoint), check.Reason);
        StringAssert.Contains(check.Reason, McpLocalEndpointAllowList.VariableName);
    }

    [TestMethod]
    [DataRow("--npipe", ProbePipe)]
    [DataRow("--unix-socket", "/run/app.sock")]
    [DataRow("--abstract-unix-socket", "app-socket")]
    public void Check_WithoutCurlMcpSockets_RefusesEveryEndpoint(string option, string endpoint)
    {
        McpArgumentChecker checker = new(new McpConfinementRoot(root), [NpipeOption]);

        McpArgumentCheck check = checker.Check([option, endpoint, "http://localhost/"]);

        Assert.IsFalse(check.IsAllowed);
        StringAssert.Contains(check.Reason, McpLocalEndpointAllowList.VariableName);
    }

    [TestMethod]
    public void Check_SocketInsideTheRoot_IsNotAllowedByTheRootAlone()
    {
        McpArgumentChecker checker = new(new McpConfinementRoot(root), [NpipeOption], McpLocalEndpointAllowList.None);

        McpArgumentCheck check = checker.Check(["--unix-socket", Path.Combine(root, "s.sock"), "http://localhost/"]);

        Assert.IsFalse(check.IsAllowed);
        StringAssert.Contains(check.Reason, McpLocalEndpointAllowList.VariableName);
    }

    [TestMethod]
    public void Check_ListedEndpointWithNoRoot_IsAllowed()
    {
        McpArgumentChecker checker = new(McpConfinementRoot.NotConfigured, [NpipeOption], McpLocalEndpointAllowList.FromEnvironment(_ => ProbePipe));

        Assert.IsTrue(checker.Check(["--npipe=" + ProbePipe, "http://localhost/"]).IsAllowed);
    }

    [TestMethod]
    public void Check_UnlistedEndpointInAConfigFile_IsRefusedNamingTheLine()
    {
        string config = Path.Combine(root, "c.cfg");
        File.WriteAllText(config, "unix-socket = \"/var/run/docker.sock\"\n");
        McpArgumentChecker checker = CheckerAllowing(ProbePipe);

        McpArgumentCheck check = checker.Check(["-K", config, "http://localhost/"]);

        Assert.IsFalse(check.IsAllowed);
        StringAssert.StartsWith(check.Reason, $"In config file '{config}', line 1: --unix-socket '/var/run/docker.sock'");
    }

    private McpArgumentChecker CheckerAllowing(string variableValue) =>
        new(new McpConfinementRoot(root), [NpipeOption], McpLocalEndpointAllowList.FromEnvironment(_ => variableValue));
}
