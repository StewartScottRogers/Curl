namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>C2SP <c>signed-note</c>, with that specification's own example note and key.</summary>
[TestClass]
public sealed class SignedNoteTests
{
    private const string Signature = "Uw2QOkn8srV1yJGh2VYRlL1Tnagv1YEq6TfXppzi2ONncAlTgK7Ztg1ERYNZXsYjOBH3mFXmRKuwHjG1Yu72IneyaQM=";
    private const string Line = "\u2014 example.com/foo " + Signature + "\n";
    private const string Example = "This is an example message.\n\n" + Line;

    private static readonly TransparencyLogKey Key = new([], [.. Convert.FromHexString("302a300506032b6570032100"), .. Convert.FromBase64String("AekyeRrm56hApGFkyQR4ZCbV54Id2LKaANYcrnKv3U2k")[1..]], ValidityPeriod.Always, "example.com/foo");

    [TestMethod]
    public void IsSignedBy_TheSpecificationsExample_IsTrueForItsKey()
    {
        var note = SignedNote.Parse(Example)!;

        Assert.AreEqual("This is an example message.\n", note.Text);
        Assert.AreEqual("530D903A", Convert.ToHexString(Key.CheckpointKeyId));
        Assert.IsTrue(note.IsSignedBy(Key));
    }

    [TestMethod]
    public void IsSignedBy_LinesByUnknownKeysBesideIt_AreIgnored()
    {
        var unknown = "\u2014 witness.example/w1 AAAAAAE=\n";
        var sameNameOtherId = "\u2014 example.com/foo AAAAAAE=\n";

        Assert.IsTrue(SignedNote.Parse("This is an example message.\n\n" + string.Concat(Enumerable.Repeat(unknown, 20)) + sameNameOtherId + Line)!.IsSignedBy(Key));
        Assert.IsFalse(SignedNote.Parse("This is an example message.\n\n" + unknown + sameNameOtherId)!.IsSignedBy(Key));
    }

    [TestMethod]
    public void IsSignedBy_AnotherTextNameOrSignature_IsFalse()
    {
        Assert.IsFalse(SignedNote.Parse(Example.Replace("example message", "exemplary message", StringComparison.Ordinal))!.IsSignedBy(Key), "another text");
        Assert.IsFalse(SignedNote.Parse(Example)!.IsSignedBy(Key with { Name = "example.com/bar" }), "another name");
        Assert.IsFalse(SignedNote.Parse(Example.Replace("neyaQM=", "neyaQQ=", StringComparison.Ordinal))!.IsSignedBy(Key), "another signature");
        Assert.IsFalse(SignedNote.Parse("text\n\n\u2014 example.com/foo Uw2QOgE=\n")!.IsSignedBy(Key), "a signature of one byte");
    }

    [TestMethod]
    public void IsSignedBy_TwoLinesByTheKey_IsFalse_TlogCheckpointSignatures()
    {
        Assert.IsFalse(SignedNote.Parse(Example + Line)!.IsSignedBy(Key));
    }

    [TestMethod]
    public void Parse_ATextWithEmptyLines_SplitsAtTheLastOne()
    {
        Assert.AreEqual("one\n\ntwo\n", SignedNote.Parse("one\n\ntwo\n\n" + Line)!.Text);
    }

    [TestMethod]
    [DataRow("", DisplayName = "empty")]
    [DataRow("text\n" + Line, DisplayName = "no empty line")]
    [DataRow("text\n\n", DisplayName = "no signature")]
    [DataRow("text\n\n\u2014 example.com/foo " + Signature, DisplayName = "no last newline")]
    [DataRow("text\r\n\n" + Line, DisplayName = "a control character")]
    [DataRow("text\n\n- example.com/foo " + Signature + "\n", DisplayName = "a hyphen for the dash")]
    [DataRow("text\n\n\u2014 " + Signature + "\n", DisplayName = "no key name")]
    [DataRow("text\n\n\u2014  " + Signature + "\n", DisplayName = "an empty key name")]
    [DataRow("text\n\n\u2014 a+b " + Signature + "\n", DisplayName = "a plus in the key name")]
    [DataRow("text\n\n\u2014 a\u00a0b " + Signature + "\n", DisplayName = "a no-break space in the key name")]
    [DataRow("text\n\n\u2014 a b " + Signature + "\n", DisplayName = "a third field")]
    [DataRow("text\n\n\u2014 a AAAAAA==\n", DisplayName = "a key ID without a signature")]
    [DataRow("text\n\n\u2014 a !!\n", DisplayName = "not base64")]
    [DataRow("text\n\n\u2014 a AAAAAAF=\n", DisplayName = "base64 that is not canonical")]
    [DataRow("text\n\n" + Line + "junk\n", DisplayName = "a malformed line after a good one")]
    public void Parse_NotASignedNote_GivesNone(string note)
    {
        Assert.IsNull(SignedNote.Parse(note));
    }
}
