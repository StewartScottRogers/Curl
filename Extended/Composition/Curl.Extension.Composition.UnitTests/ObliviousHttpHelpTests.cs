namespace Curl.Extension.Composition;

/// <summary>EXT-259 (BL-7288): both extension help outputs say that <c>--ohttp-relay</c> needs <c>--ohttp-keys</c>.</summary>
[TestClass]
public sealed class ObliviousHttpHelpTests
{
    [TestMethod]
    public void ExtendedHelp_OhttpRelayLine_SaysItNeedsOhttpKeys()
    {
        string line = ExtensionListing.Lines(_ => null).Single(text => text.StartsWith("ohttp-relay:", StringComparison.Ordinal));

        StringAssert.Contains(line, "--ohttp-relay needs --ohttp-keys");
    }

    [TestMethod]
    public void AiHelp_OhttpRelaySection_SaysItNeedsOhttpKeys()
    {
        string markdown = ExtensionListing.Markdown(_ => null);
        int start = markdown.IndexOf("## ohttp-relay\n", StringComparison.Ordinal);

        StringAssert.Contains(markdown[start..markdown.IndexOf("\n## ", start + 1, StringComparison.Ordinal)], "--ohttp-relay needs --ohttp-keys");
    }
}
