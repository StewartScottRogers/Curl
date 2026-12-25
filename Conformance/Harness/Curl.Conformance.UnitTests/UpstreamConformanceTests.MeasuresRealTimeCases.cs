namespace Curl.Conformance;

public sealed partial class UpstreamConformanceTests
{
    // Cases whose verdict depends on real time: a limit of ten seconds or less has to pass at one particular step of the
    // transfer and not before it, or, for 1792, a postcheck measures the seconds taken. Run beside the other cases, on
    // as many threads as there are processors, they are judged on how busy the computer is, so each has a turn of its
    // own after the others (BL-7368).
    private static readonly IReadOnlySet<int> MeasuresRealTimeCases = new HashSet<int> { 29, 190, 303, 1086, 1112, 1208, 1209, 1696, 1792, 2101, 3017, 5029, 5032 };

    /// <summary>One row per vendored case in <see cref="MeasuresRealTimeCases" />, as <see cref="UpstreamCases" /> gives the others.</summary>
    public static IEnumerable<TestDataRow<int>> UpstreamCasesThatMeasureRealTime =>
        VendoredCaseNumbers.Where(MeasuresRealTimeCases.Contains).Select(UpstreamCaseRow);

    [TestMethod]
    [TestCategory("Conformance")]
    [DynamicData(nameof(UpstreamCasesThatMeasureRealTime))]
    [DoNotParallelize]
    public Task UpstreamCase_RunThroughCurl_HoldsTheRatchetWithNoOtherTestRunning(int testNumber) =>
        UpstreamCase_RunThroughCurl_HoldsTheRatchet(testNumber);

    [TestMethod]
    public void UpstreamCases_AndThoseThatMeasureRealTime_HoldEveryVendoredCaseOnce()
    {
        int[] beside = [.. UpstreamCases.Select(row => row.Value)];
        int[] alone = [.. UpstreamCasesThatMeasureRealTime.Select(row => row.Value)];

        CollectionAssert.AreEquivalent(VendoredCaseNumbers.ToArray(), beside.Concat(alone).ToArray());
        CollectionAssert.AreEquivalent(MeasuresRealTimeCases.ToArray(), alone);
    }
}
