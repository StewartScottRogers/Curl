using Curl.Api.Codes;
using Libcurl.Mime;

namespace Libcurl.UnitTests.Mime.Mime;

[TestClass]
public sealed class CurlMimeFreeTests
{
    [TestMethod]
    public void Dispose_CallsEachPartsFreeCallbackOnceAndNotAgain()
    {
        using var mime = new CurlMime(new FakeMimeBuilder());
        int first = 0;
        int second = 0;
        mime.AddPart().SetDataCallback(0, _ => 0, null, () => first++);
        mime.AddPart().SetDataCallback(0, _ => 0, null, () => second++);
        mime.AddPart().SetName("no data at all");

        mime.Dispose();
        mime.Dispose();

        Assert.AreEqual(1, first);
        Assert.AreEqual(1, second);
    }

    [TestMethod]
    public void Dispose_FreesTheNestedHandlesOfItsPartsAndTheirCallbacks()
    {
        var root = new CurlMime(new FakeMimeBuilder());
        var middle = new CurlMime(new FakeMimeBuilder());
        var leaf = new CurlMime(new FakeMimeBuilder());
        int freed = 0;
        root.AddPart().SetSubParts(middle);
        middle.AddPart().SetSubParts(leaf);
        leaf.AddPart().SetDataCallback(0, _ => 0, null, () => freed++);

        root.Dispose();

        Assert.IsTrue(middle.IsFreed);
        Assert.IsTrue(leaf.IsFreed);
        Assert.AreEqual(1, freed);
    }

    [TestMethod]
    public void Dispose_ANestedHandleFreedBefore_IsLeftAlone()
    {
        var root = new CurlMime(new FakeMimeBuilder());
        var nested = new CurlMime(new FakeMimeBuilder());
        root.AddPart().SetSubParts(nested);
        nested.Dispose();

        root.Dispose();

        Assert.IsTrue(root.IsFreed);
    }

    [TestMethod]
    public void Dispose_FiftyNestedLevels_FreesEveryLevel()
    {
        var root = new CurlMime(new FakeMimeBuilder());
        var levels = new List<CurlMime> { root };
        NestLevels(root, 50, levels);

        root.Dispose();

        Assert.IsTrue(levels.All(level => level.IsFreed));
    }

    [TestMethod]
    public void SetDataCallback_ReplacedByEachOtherDataSetter_CallsTheFreeCallbackOnce()
    {
        using var mime = new CurlMime(new FakeMimeBuilder());
        int freed = 0;
        CurlMimePart part = mime.AddPart();

        part.SetDataCallback(0, _ => 0, null, () => freed++);
        part.SetData("text");
        Assert.AreEqual(1, freed);
        part.SetDataCallback(0, _ => 0, null, () => freed++);
        part.SetData([1, 2]);
        Assert.AreEqual(2, freed);
        part.SetDataCallback(0, _ => 0, null, () => freed++);
        part.SetFileData("path");
        Assert.AreEqual(3, freed);
        part.SetDataCallback(0, _ => 0, null, () => freed++);
        part.SetDataCallback(0, _ => 0, null, null);
        Assert.AreEqual(4, freed);
        part.SetDataCallback(0, _ => 0, null, () => freed++);
        part.SetSubParts(null);
        Assert.AreEqual(5, freed);
    }

    [TestMethod]
    public void SetDataCallback_TheEngineRefuses_KeepsNoFreeCallbackAndReleasesNothing()
    {
        var builder = new FakeMimeBuilder();
        using var mime = new CurlMime(builder);
        int freed = 0;
        CurlMimePart part = mime.AddPart();
        part.SetDataCallback(0, _ => 0, null, () => freed++);
        builder.Parts.Single().Result = CurlCode.OutOfMemory;

        Assert.AreEqual(CurlCode.OutOfMemory, part.SetDataCallback(0, _ => 0, null, () => freed += 10));
        Assert.AreEqual(CurlCode.OutOfMemory, part.SetData("x"));
        builder.Parts.Single().Result = CurlCode.Ok;
        mime.Dispose();

        Assert.AreEqual(1, freed);
    }

    [TestMethod]
    public void SetSubParts_ReplacedOrCleared_FreesTheOwnedNestedHandle()
    {
        using var mime = new CurlMime(new FakeMimeBuilder());
        var first = new CurlMime(new FakeMimeBuilder());
        var second = new CurlMime(new FakeMimeBuilder());
        CurlMimePart part = mime.AddPart();

        part.SetSubParts(first);
        part.SetSubParts(second);
        Assert.IsTrue(first.IsFreed);
        Assert.IsFalse(second.IsFreed);
        part.SetData("x");

        Assert.IsTrue(second.IsFreed);
    }

    [TestMethod]
    public void SetSubParts_TheSameHandleAgain_KeepsItAlive()
    {
        using var mime = new CurlMime(new FakeMimeBuilder());
        var nested = new CurlMime(new FakeMimeBuilder());
        CurlMimePart part = mime.AddPart();
        part.SetSubParts(nested);

        Assert.AreEqual(CurlCode.Ok, part.SetSubParts(nested));

        Assert.IsFalse(nested.IsFreed);
    }

    [TestMethod]
    public void SetSubParts_TheEngineRefuses_KeepsTheOldNestedHandle()
    {
        var builder = new FakeMimeBuilder();
        using var mime = new CurlMime(builder);
        var kept = new CurlMime(new FakeMimeBuilder());
        var refused = new CurlMime(new FakeMimeBuilder());
        CurlMimePart part = mime.AddPart();
        part.SetSubParts(kept);
        builder.Parts.Single().Result = CurlCode.BadFunctionArgument;

        Assert.AreEqual(CurlCode.BadFunctionArgument, part.SetSubParts(refused));

        Assert.IsFalse(kept.IsFreed);
        Assert.IsFalse(refused.IsFreed);
    }

    [TestMethod]
    public void IsTooDeep_PartsPastTheLimit_AreFoundAndTheLimitItselfIsNot()
    {
        var root = new CurlMime(new FakeMimeBuilder());
        var levels = new List<CurlMime> { root };
        NestLevels(root, 3, levels);
        levels[^1].AddPart();

        Assert.IsTrue(root.IsTooDeep(2, 4));
        Assert.IsFalse(root.IsTooDeep(2, 5));
    }

    [TestMethod]
    public void IsTooDeep_AnEmptyHandlePastTheLimitAndAFreedNestedHandle_AreNotTooDeep()
    {
        var root = new CurlMime(new FakeMimeBuilder());
        var levels = new List<CurlMime> { root };
        NestLevels(root, 3, levels);
        Assert.IsFalse(root.IsTooDeep(2, 4));
        levels[1].Dispose();

        Assert.IsFalse(root.IsTooDeep(2, 2));
    }

    // Each new handle is the subparts of a new part of the last one.
    private static void NestLevels(CurlMime root, int count, List<CurlMime> levels)
    {
        CurlMime current = root;
        for (int i = 0; i < count; i++)
        {
            var next = new CurlMime(new FakeMimeBuilder());
            current.AddPart().SetSubParts(next);
            levels.Add(next);
            current = next;
        }
    }
}
