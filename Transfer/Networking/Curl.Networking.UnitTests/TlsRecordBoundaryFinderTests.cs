namespace Curl.Networking;

/// <summary>Pins where <see cref="TlsRecordBoundaryFinder" /> ends a record, however the received bytes are cut (STD-530).</summary>
[TestClass]
public sealed class TlsRecordBoundaryFinderTests
{
    private static readonly byte[] TwoRecords = [23, 3, 3, 0, 2, 0xA, 0xB, 21, 3, 3, 0, 1, 0xC];

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(13)]
    public void TakeToRecordEnd_StreamCutIntoPieces_EndsAtEachRecordsLastByte(int pieceLength)
    {
        var finder = new TlsRecordBoundaryFinder();
        var ends = new List<int>();
        for (var position = 0; position < TwoRecords.Length;)
        {
            var pieceEnd = Math.Min(TwoRecords.Length, ((position / pieceLength) + 1) * pieceLength);
            position += finder.TakeToRecordEnd(TwoRecords.AsSpan(position..pieceEnd));
            if (position < pieceEnd || position == TwoRecords.Length)
            {
                ends.Add(position);
            }
        }

        Assert.AreEqual(TwoRecords.Length, ends[^1]);
        Assert.IsTrue(ends.All(end => end is 7 or 13), string.Join(", ", ends));
    }

    [TestMethod]
    public void TakeToRecordEnd_RecordWithAnEmptyBody_EndsAtItsHeader()
    {
        Assert.AreEqual(5, new TlsRecordBoundaryFinder().TakeToRecordEnd([23, 3, 3, 0, 0, 23]));
    }

    [TestMethod]
    [DataRow(new byte[] { 23, 3, 3, 0 }, false, DisplayName = "less than a header")]
    [DataRow(new byte[] { 23, 3, 3, 0, 2, 1 }, false, DisplayName = "a body cut short")]
    [DataRow(new byte[] { 21, 3, 3, 0, 2, 1, 0 }, false, DisplayName = "an alert record")]
    [DataRow(new byte[] { 23, 3, 3, 0, 2, 1, 0 }, true, DisplayName = "a whole record")]
    [DataRow(new byte[] { 23, 3, 3, 0, 2, 1, 0, 23 }, true, DisplayName = "a whole record and more")]
    public void StartsWithWholeApplicationDataRecord_IsTrueOnlyForAWholeOne(byte[] bytes, bool expected)
    {
        Assert.AreEqual(expected, TlsRecordBoundaryFinder.StartsWithWholeApplicationDataRecord(bytes));
    }
}
