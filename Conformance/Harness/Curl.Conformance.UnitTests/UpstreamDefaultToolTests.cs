using Curl.Testing;

namespace Curl.Conformance;

/// <summary>
/// Pins the program <see cref="UpstreamDefaultTool"/> gives a case without a <c>&lt;client&gt;&lt;tool&gt;</c>
/// part, as runtests.pl at curl-8_23_0 chooses it from the case's keywords (BL-6191).
/// </summary>
[TestClass]
public sealed class UpstreamDefaultToolTests
{
    /// <summary>Gets or sets the MSTest context.</summary>
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("<info>\n<keywords>\nHTTP\nlibtest\n</keywords>\n</info>\n<client>\n<name>\nx\n</name>\n</client>\n", "lib501")]
    [DataRow("<info>\n<keywords>\nunittest\n</keywords>\n</info>\n", "unit501")]
    [DataRow("<info>\n<keywords>\ntunittest\n</keywords>\n</info>\n", "tool501")]
    [DataRow("<info>\n<keywords>\nlibtest\n</keywords>\n</info>\n<client>\n<tool>\nlib500\n</tool>\n</client>\n", "lib500")]
    [DataRow("<info>\n<keywords>\nHTTP\n</keywords>\n</info>\n", "")]
    [DataRow("<client>\n<name>\nno keywords\n</name>\n</client>\n", "")]
    public void WithDefaultTool_GivesTheProgramTheKeywordsName(string sections, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("test sections", sections);

        UpstreamTestCase testCase = UpstreamDefaultTool.WithDefaultTool(ParsedTestCase.From(sections), 501);
        string tool = UpstreamTestPartBodies.Text(testCase.Find("client", "tool")).Trim();
        diagnostics.Act("tool", tool);

        diagnostics.Assert("tool", expected, tool);
        Assert.AreEqual(expected, tool);
    }

    [TestMethod]
    public void WithDefaultTool_CaseWithoutKeywordOrWithTool_IsReturnedAsItIs()
    {
        UpstreamTestCase plain = ParsedTestCase.From("<info>\n<keywords>\nHTTP\n</keywords>\n</info>\n");
        UpstreamTestCase withTool = ParsedTestCase.From("<info>\n<keywords>\nlibtest\n</keywords>\n</info>\n<client>\n<tool>\nlib500\n</tool>\n</client>\n");

        Assert.AreSame(plain, UpstreamDefaultTool.WithDefaultTool(plain, 1));
        Assert.AreSame(withTool, UpstreamDefaultTool.WithDefaultTool(withTool, 1));
    }

    [TestMethod]
    public void WithDefaultTool_NullCase_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => UpstreamDefaultTool.WithDefaultTool(null!, 1));
}
