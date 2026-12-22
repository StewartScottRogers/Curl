namespace Curl.Protocol.Abstractions.UnitTests;

[TestClass]
public sealed class OutputDeliveryConfirmationTests
{
    [TestMethod]
    public async Task FlushConfirmingDeliveryAsync_RequestsConfirmationOnlyWhileItFlushes()
    {
        using var output = new ObservingStream();

        await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, CancellationToken.None);
        await output.FlushAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { true, false }, output.RequestedAtEachFlush);
        Assert.IsFalse(OutputDeliveryConfirmation.IsRequested);
    }

    [TestMethod]
    public async Task FlushConfirmingDeliveryAsync_FlushThrows_Throws()
    {
        using var output = new ObservingStream { Fails = true };

        await Assert.ThrowsExactlyAsync<IOException>(
            () => OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, CancellationToken.None));

        Assert.IsFalse(OutputDeliveryConfirmation.IsRequested);
    }

    private sealed class ObservingStream : MemoryStream
    {
        public List<bool> RequestedAtEachFlush { get; } = [];

        public bool Fails { get; init; }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            RequestedAtEachFlush.Add(OutputDeliveryConfirmation.IsRequested);
            return Fails ? Task.FromException(new IOException("lost")) : Task.CompletedTask;
        }
    }
}
