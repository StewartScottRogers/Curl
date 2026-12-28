using System.Text;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>Where a helper's standard error goes (BL-7369).</summary>
[TestClass]
public sealed class HelperStandardErrorTests
{
    [TestMethod]
    public async Task Start_WithStandardErrorRedirected_CopiesTheHelpersBytesThereBeforeDisposing()
    {
        StandInExtensionProcess process = new(string.Empty) { StandardError = new MemoryStream(Encoding.UTF8.GetBytes("helper says no\n")) };
        StandInExtensionProcessStarter starter = new(process);
        using MemoryStream redirected = new();

        await using (new ExtensionHelperProcessStarter(starter, () => redirected).Start("curl-proto-x", "x://h/").ConfigureAwait(false))
        {
        }

        Assert.IsTrue(starter.PipedStandardError);
        Assert.AreEqual("helper says no\n", Encoding.UTF8.GetString(redirected.ToArray()));
        Assert.IsTrue(process.IsKilled && process.IsDisposed);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "no --stderr given by the host")]
    [DataRow(true, DisplayName = "no --stderr on the command line")]
    public async Task Start_WithoutARedirect_LeavesTheHelpersStandardErrorInherited(bool hasSource)
    {
        StandInExtensionProcessStarter starter = new(new StandInExtensionProcess(string.Empty));

        await using (new ExtensionHelperProcessStarter(starter, hasSource ? () => null : null).Start("curl-proto-x", "x://h/").ConfigureAwait(false))
        {
        }

        Assert.IsFalse(starter.PipedStandardError);
    }

    [TestMethod]
    public async Task Start_APipedHelperWithNoStream_CopiesNothing()
    {
        using MemoryStream redirected = new();

        await using (new ExtensionHelperProcessStarter(new StandInExtensionProcessStarter(new StandInExtensionProcess(string.Empty)), () => redirected).Start("p", "x://h/").ConfigureAwait(false))
        {
        }

        Assert.AreEqual(0, redirected.Length);
    }

    [TestMethod]
    public async Task Dispose_DestinationThatFails_EndsTheCopyWithoutFailing()
    {
        StandInExtensionProcess process = new(string.Empty) { StandardError = new MemoryStream([1]) };
        MemoryStream closed = new();
        await closed.DisposeAsync();

        await using (new ExtensionHelperProcessStarter(new StandInExtensionProcessStarter(process), () => closed).Start("p", "x://h/").ConfigureAwait(false))
        {
        }

        Assert.IsTrue(process.IsDisposed);
    }

    [TestMethod]
    public async Task Dispose_PipeThatStaysOpen_GivesUpAfterTheDrainLimit()
    {
        StandInExtensionProcess process = new(string.Empty) { StandardError = new NeverEndingStream() };
        using MemoryStream redirected = new();

        await using (new ExtensionHelperProcessStarter(new StandInExtensionProcessStarter(process), () => redirected).Start("p", "x://h/").ConfigureAwait(false))
        {
        }

        Assert.IsTrue(process.IsDisposed);
    }

    private sealed class NeverEndingStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            new(new TaskCompletionSource<int>().Task);
    }
}
