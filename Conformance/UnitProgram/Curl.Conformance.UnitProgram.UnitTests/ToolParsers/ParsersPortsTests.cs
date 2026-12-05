using System.Text;
using Curl.Conformance.UnitProgram.ToolParsers;

namespace Curl.Conformance.UnitProgram.UnitTests.ToolParsers;

[TestClass]
public sealed class ParsersPortsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RunAsync_Unit1664_WritesEveryTableToStandardOutputAndFailsNothing()
    {
        using MemoryStream standardOutput = new();

        UnitProgramResult result = await new Unit1664StrParse().RunAsync(new UnitProgramContext(1664, []) { StandardOutput = standardOutput }, TestContext.CancellationToken);

        string[] lines = Encoding.ASCII.GetString(standardOutput.ToArray()).Split('\n');
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("curlx_str_word", lines[0]);
        Assert.AreEqual("0: (\"word\") 0, \"word\" [4], line 4", lines[1]);
        Assert.AreEqual("19: (\"ABCDEF\") 0, [11259375] line 6", lines[^2]);
        Assert.AreEqual(string.Empty, lines[^1]);
    }

    [TestMethod]
    public void Lines_NewlineTable_WritesEachByteAsHexAndTheEmptyTextAsNul()
    {
        IReadOnlyList<string> lines = Unit1664StrParse.Lines();

        int title = lines.ToList().IndexOf("curlx_str_newline");
        Assert.AreEqual("6: (%0a) 0, line 1", lines[title + 7]);
        Assert.AreEqual("9: (%0c) 6, line 0", lines[title + 10]);
        Assert.AreEqual("10: (%00) 6, line 0", lines[title + 11]);
    }

    [TestMethod]
    public async Task RunAsync_NullContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit1664StrParse().RunAsync(null!, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit3211UintSets().RunAsync(null!, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Unit4781DateNames().RunAsync(null!, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task RunAsync_Unit3211_PassesEveryCheckAndNamesTheTwoNumberLists()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await new Unit3211UintSets().RunAsync(new UnitProgramContext(3211, []) { StandardError = standardError }, TestContext.CancellationToken);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(
            $"test s1, capacity=100, 10 numbers{Environment.NewLine}test s2, capacity=1000, 64 numbers{Environment.NewLine}",
            standardError.ToString());
    }

    [TestMethod]
    public async Task RunAsync_Unit4781_EveryRowAnswersAsExpected()
    {
        using StringWriter standardError = new();

        UnitProgramResult result = await new Unit4781DateNames().RunAsync(new UnitProgramContext(4781, []) { StandardError = standardError }, TestContext.CancellationToken);

        Assert.AreEqual(string.Empty, standardError.ToString());
        Assert.AreEqual(0, result.ExitCode);
    }

    [TestMethod]
    public void ResultOf_WrongRows_IsBadFunctionArgument()
    {
        Assert.AreEqual(0, Unit4781DateNames.ResultOf(0).ExitCode);
        Assert.AreEqual(43, Unit4781DateNames.ResultOf(2).ExitCode);
    }

    [TestMethod]
    public void CountWrongRows_RowThatDiffers_WritesItAndCountsIt()
    {
        using StringWriter standardError = new();

        int errors = Unit4781DateNames.CountWrongRows(standardError, "Day", [("mon", 0), ("tue", 5)], name => name == "mon" ? 0 : 1);

        Assert.AreEqual(1, errors);
        Assert.AreEqual($"Day: tue returned 1, expected 5{Environment.NewLine}", standardError.ToString());
    }

    [TestMethod]
    public void CountWrongRows_NullArguments_Throw()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Unit4781DateNames.CountWrongRows(null!, "Day", [], _ => 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => Unit4781DateNames.CountWrongRows(TextWriter.Null, "Day", null!, _ => 0));
        Assert.ThrowsExactly<ArgumentNullException>(() => Unit4781DateNames.CountWrongRows(TextWriter.Null, "Day", [], null!));
    }

    [TestMethod]
    public void QuotedWord_BackslashAsTheLastByte_IsOneByteAndTheQuoteIsMissing()
    {
        int position = 0;

        int result = CurlxStrParse.QuotedWord("\"ab\\", ref position, 7, out string word);

        Assert.AreEqual(CurlxStrParse.EndQuote, result);
        Assert.AreEqual(string.Empty, word);
        Assert.AreEqual(0, position);
    }

    [TestMethod]
    public void Readers_NullText_Throw()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => { int position = 0; CurlxStrParse.Until(null!, ref position, 1, ' ', out _); });
        Assert.ThrowsExactly<ArgumentNullException>(() => { int position = 0; CurlxStrParse.QuotedWord(null!, ref position, 1, out _); });
        Assert.ThrowsExactly<ArgumentNullException>(() => { int position = 0; CurlxStrParse.Single(null!, ref position, 'a'); });
        Assert.ThrowsExactly<ArgumentNullException>(() => { int position = 0; CurlxStrParse.NewlineByte(null!, ref position); });
        Assert.ThrowsExactly<ArgumentNullException>(() => { int position = 0; CurlxStrParse.Number(null!, ref position, 1, out _); });
    }

    [TestMethod]
    public void Number_ReadFromAMiddlePosition_MovesThePositionPastTheDigits()
    {
        int position = 2;

        int result = CurlxStrParse.Number("ab123c", ref position, 1000, out long number);

        Assert.AreEqual(CurlxStrParse.Ok, result);
        Assert.AreEqual(123, number);
        Assert.AreEqual(5, position);
    }

    [TestMethod]
    public void Uint32BitSet_NothingInIt_HasNoFirstAndNoNext()
    {
        Uint32BitSet set = new();
        set.Resize(130);

        Assert.AreEqual(192u, set.Capacity);
        Assert.IsFalse(set.TryGetFirst(out uint first));
        Assert.AreEqual(uint.MaxValue, first);
        set.Add(70);
        Assert.IsFalse(set.TryGetNext(70, out uint next));
        Assert.AreEqual(uint.MaxValue, next);
        Assert.IsTrue(set.TryGetNext(3, out next));
        Assert.AreEqual(70u, next);
    }

    [TestMethod]
    public void Uint32BitSet_NumberAtOrAboveTheCapacity_IsNotAddedRemovedOrFound()
    {
        Uint32BitSet set = new();
        set.Resize(64);

        Assert.IsFalse(set.Add(64));
        set.Remove(64);
        Assert.IsFalse(set.Contains(64));
        Assert.IsTrue(set.Add(63));
        Assert.IsTrue(set.Contains(63));
        Assert.AreEqual(1u, set.Count);
    }

    [TestMethod]
    public void Uint32BitSet_ResizedSmaller_DropsTheNumbersAboveTheNewCapacity()
    {
        Uint32BitSet set = new();
        set.Resize(200);
        set.Add(10);
        set.Add(150);

        set.Resize(64);

        Assert.IsTrue(set.Contains(10));
        Assert.IsFalse(set.Contains(150));
        Assert.IsTrue(set.TryGetNext(uint.MaxValue, out uint next));
        Assert.AreEqual(10u, next);
    }

    [TestMethod]
    public void U8StringSet_NullString_UnsetsTheId()
    {
        U8StringSet set = new();
        set.Set(4, "four");

        set.Set(4, null);

        Assert.IsNull(set.Get(4));
        Assert.AreEqual(0, set.Count);
    }

    [TestMethod]
    public void U32PointerSet_NullObject_UnsetsTheId()
    {
        U32PointerSet set = new();
        set.Set(4_000_000_000, "far");
        Assert.AreEqual("far", set.Get(4_000_000_000));

        set.Set(4_000_000_000, null);

        Assert.IsNull(set.Get(4_000_000_000));
        Assert.AreEqual(0, set.Count);
    }

    [TestMethod]
    public void PointerArray_NullIndexPastTheEndAndTheMiddle_AreAnsweredAsTheCDoes()
    {
        PointerArray array = new();
        object first = new();
        object second = new();
        object third = new();

        Assert.IsFalse(array.Add(null));
        array.Add(first);
        array.Add(second);
        array.Add(third);

        Assert.IsNull(array.Get(3));
        Assert.IsNull(array.Remove(3));
        Assert.AreSame(second, array.Remove(1));
        Assert.AreEqual(2, array.Count);
        Assert.AreSame(third, array.Get(1));
    }
}
