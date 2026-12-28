namespace Curl.Console.UnitTests;

[TestClass]
public sealed class StandardDescriptorReopeningTests
{
    [TestMethod]
    public void Reopen_EveryDescriptorInherited_OpensNothingAndGoesOn_Std629()
    {
        List<string> calls = [];

        Reopen([], calls, opened: 7);

        Assert.IsEmpty(calls);
    }

    [TestMethod]
    [DataRow(0, "open 0")]
    [DataRow(1, "open 1")]
    [DataRow(2, "open 1")]
    public void Reopen_AClosedDescriptorThatOpenTakes_IsOpenedForItsDirectionAndTheImageReplaced_Std629(int closed, string open)
    {
        List<string> calls = [];

        Reopen([closed], calls, opened: closed);

        CollectionAssert.AreEqual(new[] { open, "replace" }, calls);
    }

    [TestMethod]
    public void Reopen_ADescriptorTheRuntimeTook_HasDevNullPutOverItAndTheSpareClosed_Std632()
    {
        List<string> calls = [];

        Reopen([2], calls, opened: 7);

        CollectionAssert.AreEqual(new[] { "open 1", "dup 7 2", "close 7", "replace" }, calls);
    }

    [TestMethod]
    public void Reopen_AnOpenThatGivesAnotherStandardNumber_LeavesItForItsOwnTurn_Std632()
    {
        List<string> calls = [];

        Reopen([0, 1], calls, opened: 1);

        CollectionAssert.AreEqual(new[] { "open 0", "dup 1 0", "open 1", "replace" }, calls);
    }

    [TestMethod]
    [DataRow(-1, true)]
    [DataRow(7, false)]
    public void Reopen_WhenDevNullCannotBePutThere_GoesOnWithoutReplacingTheImage(int opened, bool duplicates)
    {
        List<string> calls = [];

        Reopen([1], calls, opened, duplicates);

        Assert.DoesNotContain("replace", calls);
    }

    private static void Reopen(int[] closed, List<string> calls, int opened, bool duplicates = true) =>
        StandardDescriptorReopening.Reopen(
            descriptor => !closed.Contains(descriptor),
            flags =>
            {
                calls.Add($"open {flags}");
                return opened;
            },
            (from, to) =>
            {
                calls.Add($"dup {from} {to}");
                return duplicates ? to : -1;
            },
            descriptor =>
            {
                calls.Add($"close {descriptor}");
                return 0;
            },
            () => calls.Add("replace"));
}
