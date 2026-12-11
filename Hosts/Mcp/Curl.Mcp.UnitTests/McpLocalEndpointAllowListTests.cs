namespace Curl.Mcp;

/// <summary>Tests for <see cref="McpLocalEndpointAllowList" />, <c>CURL_MCP_SOCKETS</c> (ADR-1627).</summary>
[TestClass]
public sealed class McpLocalEndpointAllowListTests
{
    private static readonly string Separator = Path.PathSeparator.ToString();

    [TestMethod]
    public void FromEnvironment_Unset_AllowsNothing()
    {
        McpLocalEndpointAllowList list = McpLocalEndpointAllowList.FromEnvironment(_ => null);

        Assert.AreSame(McpLocalEndpointAllowList.None, list);
        Assert.IsFalse(list.Allows(@"\\.\pipe\docker_engine"));
        Assert.IsFalse(list.Allows("/var/run/docker.sock"));
        Assert.AreEqual(0, list.Entries.Count);
    }

    [TestMethod]
    public void FromEnvironment_ReadsCurlMcpSockets()
    {
        string? asked = null;
        McpLocalEndpointAllowList list = McpLocalEndpointAllowList.FromEnvironment(name =>
        {
            asked = name;
            return "/run/app.sock";
        });

        Assert.AreEqual("CURL_MCP_SOCKETS", asked);
        Assert.IsTrue(list.Allows("/run/app.sock"));
    }

    [TestMethod]
    public void FromEnvironment_NullReader_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => McpLocalEndpointAllowList.FromEnvironment(null!));

    [TestMethod]
    public void Allows_ExactEntry_MatchesOnlyThatNameOrdinally()
    {
        McpLocalEndpointAllowList list = McpLocalEndpointAllowList.FromEnvironment(_ => @"\\.\pipe\surly-probe" + Separator + "/run/app.sock");

        Assert.IsTrue(list.Allows(@"\\.\pipe\surly-probe"));
        Assert.IsTrue(list.Allows("/run/app.sock"));
        Assert.IsFalse(list.Allows(@"\\.\pipe\surly-probe2"));
        Assert.IsFalse(list.Allows(@"\\.\PIPE\surly-probe"));
        Assert.IsFalse(list.Allows("/run/app.sock/"));
    }

    [TestMethod]
    public void Allows_EntryEndingInStar_MatchesThePrefix()
    {
        McpLocalEndpointAllowList list = McpLocalEndpointAllowList.FromEnvironment(_ => @"\\.\pipe\surly-*");

        Assert.IsTrue(list.Allows(@"\\.\pipe\surly-"));
        Assert.IsTrue(list.Allows(@"\\.\pipe\surly-probe"));
        Assert.IsFalse(list.Allows(@"\\.\pipe\docker_engine"));
    }

    [TestMethod]
    public void FromEnvironment_EmptyEntries_AreDropped()
    {
        McpLocalEndpointAllowList list = McpLocalEndpointAllowList.FromEnvironment(_ => Separator + "abc" + Separator);

        CollectionAssert.AreEqual(new[] { "abc" }, list.Entries.ToArray());
        Assert.IsFalse(list.Allows(string.Empty));
    }

    [TestMethod]
    public void Constructor_NullEntries_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => new McpLocalEndpointAllowList(null!));

    [TestMethod]
    public void Allows_Null_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => McpLocalEndpointAllowList.None.Allows(null!));

    [TestMethod]
    public void RefusalReason_NamesTheOptionTheValueAndTheVariable()
    {
        string reason = McpLocalEndpointAllowList.RefusalReason("--npipe", @"\\.\pipe\x");

        Assert.AreEqual(
            $@"--npipe '\\.\pipe\x' names a local named pipe or socket, which CURL_MCP_ROOT does not confine and CURL_MCP_SOCKETS does not list; "
            + $"the server connects only through the pipes and sockets CURL_MCP_SOCKETS lists ('{Path.PathSeparator}'-separated; an entry ending in * matches every name it starts).",
            reason);
    }
}
