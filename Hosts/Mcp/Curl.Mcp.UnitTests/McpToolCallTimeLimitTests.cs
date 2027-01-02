namespace Curl.Mcp;

[TestClass]
public sealed class McpToolCallTimeLimitTests
{
    [TestMethod]
    [DataRow(null, null)]
    [DataRow("", null)]
    [DataRow("1", 1)]
    [DataRow("86400", 86400)]
    public void FromEnvironment_UnsetOrInRange_GivesTheLimit(string? value, int? seconds)
    {
        TimeSpan? limit = McpToolCallTimeLimit.FromEnvironment(name => name == McpToolCallTimeLimit.VariableName ? value : null);

        Assert.AreEqual(seconds is { } count ? TimeSpan.FromSeconds(count) : null, limit);
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("86401")]
    [DataRow("-1")]
    [DataRow("soon")]
    public void FromEnvironment_AnythingElse_ThrowsNamingTheVariable(string value)
    {
        McpConfigurationException refused = Assert.ThrowsExactly<McpConfigurationException>(() => McpToolCallTimeLimit.FromEnvironment(_ => value));

        StringAssert.StartsWith(refused.Message, McpToolCallTimeLimit.VariableName + " ");
    }
}
