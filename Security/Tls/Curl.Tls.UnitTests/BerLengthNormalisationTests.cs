using System.Formats.Asn1;

namespace Curl.Tls;

/// <summary>Checks <see cref="BerLengthNormalisation" /> against encodings written by hand from X.690 sections 8.1.3 and 10.1.</summary>
[TestClass]
public sealed class BerLengthNormalisationTests
{
    private const int DeepestNesting = 30;

    [TestMethod]
    [DataRow("0500", "0500", DisplayName = "DER already")]
    [DataRow("30840000000302010A", "300302010A", DisplayName = "four-byte length")]
    [DataRow("308104 0281010A", "300302010A", DisplayName = "one-byte long forms, nested")]
    [DataRow("3080 02010A 0000", "300302010A", DisplayName = "indefinite length")]
    [DataRow("3080 A080 020101 0000 8200 0000", "3007A0030201018200", DisplayName = "indefinite lengths, nested")]
    [DataRow("2480 040161 040162 0000", "2406040161040162", DisplayName = "string in parts stays in parts")]
    [DataRow("BF8148 820003 020101", "BF814803020101", DisplayName = "constructed, tag of three octets")]
    [DataRow("9F8148 820001 FF", "9F814801FF", DisplayName = "primitive, tag of three octets")]
    public void Normalise_WritesEachLengthInDersForm(string ber, string der) =>
        Assert.AreEqual(der, Convert.ToHexString(BerLengthNormalisation.Normalise(Convert.FromHexString(ber.Replace(" ", string.Empty, StringComparison.Ordinal)))));

    [TestMethod]
    [DataRow("3080020101", DisplayName = "indefinite length with no end")]
    [DataRow("3003020201", DisplayName = "value longer than what holds it")]
    [DataRow("30030201", DisplayName = "cut short")]
    [DataRow("", DisplayName = "no value")]
    public void Normalise_AMalformedValue_Throws(string ber) =>
        Assert.ThrowsExactly<AsnContentException>(() => BerLengthNormalisation.Normalise(Convert.FromHexString(ber)));

    [TestMethod]
    [DataRow(127, "047F")]
    [DataRow(128, "048180")]
    [DataRow(255, "0481FF")]
    [DataRow(256, "04820100")]
    [DataRow(65_535, "0482FFFF")]
    [DataRow(65_536, "0483010000")]
    public void Normalise_WritesALengthInTheFewestOctets(int length, string expectedHeader)
    {
        byte[] contents = new byte[length];
        contents.AsSpan().Fill(0x5A);
        byte[] ber = [0x04, 0x84, 0x00, (byte)(length >> 16), (byte)(length >> 8), (byte)length, .. contents];

        byte[] expected = [.. Convert.FromHexString(expectedHeader), .. contents];
        CollectionAssert.AreEqual(expected, BerLengthNormalisation.Normalise(ber));
    }

    [TestMethod]
    public void Normalise_LimitsHowDeepValuesNest()
    {
        byte[] deepest = NestedSequences(DeepestNesting);

        CollectionAssert.AreEqual(deepest, BerLengthNormalisation.Normalise(deepest));
        Assert.ThrowsExactly<AsnContentException>(() => BerLengthNormalisation.Normalise(NestedSequences(DeepestNesting + 1)));
        Assert.ThrowsExactly<AsnContentException>(() => BerLengthNormalisation.Normalise(NestedIndefiniteSequences(30_000)));
    }

    private static byte[] NestedSequences(int count)
    {
        byte[] value = [];
        for (int sequence = 0; sequence < count; sequence++)
        {
            value = [0x30, (byte)value.Length, .. value];
        }

        return value;
    }

    private static byte[] NestedIndefiniteSequences(int count) =>
        [.. Enumerable.Range(0, count).SelectMany(_ => new byte[] { 0x30, 0x80 }), .. new byte[2 * count]];
}
