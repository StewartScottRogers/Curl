namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>C2SP <c>tlog-checkpoint</c>, "Note text".</summary>
[TestClass]
public sealed class TransparencyLogCheckpointTests
{
    private const string Root = "CsUYapGGPo4dkMgIAUqom/Xajj7h2fB2MPA3j2jxq2I=";

    [TestMethod]
    [DataRow("")]
    [DataRow("an extension\nand another\n")]
    public void Parse_TheSpecificationsExample_ReadsItsThreeLines(string extensions)
    {
        var checkpoint = TransparencyLogCheckpoint.Parse("example.com/behind-the-sofa\n20852163\n" + Root + "\n" + extensions)!;

        Assert.AreEqual(("example.com/behind-the-sofa", 20852163L, Root), (checkpoint.Origin, checkpoint.TreeSize, Convert.ToBase64String(checkpoint.RootHash)));
    }

    [TestMethod]
    [DataRow("20852163\n" + Root + "\n", DisplayName = "no origin")]
    [DataRow("log\n" + Root + "\n", DisplayName = "no size")]
    [DataRow("log\n1\n", DisplayName = "no root hash")]
    [DataRow("\n1\n" + Root + "\n", DisplayName = "an empty origin")]
    [DataRow("log\n1\n" + Root + "\n\nextension\n", DisplayName = "an empty extension line")]
    [DataRow("log\n01\n" + Root + "\n", DisplayName = "a leading zero")]
    [DataRow("log\n-1\n" + Root + "\n", DisplayName = "a negative size")]
    [DataRow("log\n 1\n" + Root + "\n", DisplayName = "a space before the size")]
    [DataRow("log\n9223372036854775808\n" + Root + "\n", DisplayName = "a size past 63 bits")]
    [DataRow("log\n1\nAAAA\n", DisplayName = "a root hash of 3 bytes")]
    [DataRow("log\n1\nCsUYapGGPo4dkMgIAUqom/Xajj7h2fB2MPA3j2jxq2J=\n", DisplayName = "a root hash that is not canonical base64")]
    public void Parse_NotACheckpoint_GivesNone(string text)
    {
        Assert.IsNull(TransparencyLogCheckpoint.Parse(text));
    }

    [TestMethod]
    [DataRow("log.example", true)]
    [DataRow("log.example - 2605736670972794746", true)]
    [DataRow("log.example.org", false)]
    [DataRow("other.example", false)]
    public void IsOf_TheLogTheOriginNames_AllowsRekorV1sTreeId(string origin, bool expected)
    {
        Assert.AreEqual(expected, new TransparencyLogCheckpoint(origin, 1, []).IsOf(new([], [], ValidityPeriod.Always, "log.example")));
    }
}
