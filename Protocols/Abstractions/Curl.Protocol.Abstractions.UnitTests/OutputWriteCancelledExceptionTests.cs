namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="OutputWriteCancelledException" />: it carries its accepted byte count and the cancellation it
/// wraps, refuses a negative count, and is an <see cref="OperationCanceledException" />.
/// </summary>
[TestClass]
public sealed class OutputWriteCancelledExceptionTests
{
    [TestMethod]
    [DataRow(0)]
    [DataRow(40960)]
    public void Constructor_WithANonNegativeCount_KeepsTheCountTheMessageTheTokenAndTheCause(int bytesAccepted)
    {
        using CancellationTokenSource source = new();
        OperationCanceledException cause = new("timed out", source.Token);

        OutputWriteCancelledException exception = new(bytesAccepted, cause);

        Assert.AreEqual(bytesAccepted, exception.BytesAccepted);
        Assert.AreEqual("timed out", exception.Message);
        Assert.AreEqual(source.Token, exception.CancellationToken);
        Assert.AreSame(cause, exception.InnerException);
        Assert.IsInstanceOfType<OperationCanceledException>(exception);
    }

    [TestMethod]
    public void Constructor_WithANegativeCount_ThrowsArgumentOutOfRangeException()
    {
        ArgumentOutOfRangeException exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new OutputWriteCancelledException(-1, new OperationCanceledException()));

        Assert.AreEqual("bytesAccepted", exception.ParamName);
    }
}
