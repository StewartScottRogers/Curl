using Curl.Testing;

namespace Curl.Engine.UnitTests;

/// <summary>
/// Pins <see cref="TransferPerformer.ReturnTransferId" />: curl 8.22.0 counts no <c>%{xfer_id}</c> for a transfer it
/// skips for its <c>--etag-save</c> file (BL-6144).
/// </summary>
[TestClass]
public sealed class TransferPerformerTransferIdTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void ReturnTransferId_TheLastTaken_IsTakenAgain()
    {
        TransferPerformer performer = new(TimeProvider.System, _ => string.Empty);
        long returned = performer.TakeTransferId();

        performer.ReturnTransferId(returned);
        long next = performer.TakeTransferId();

        Diagnostics.Assert("next id", returned, next);
        Assert.AreEqual(returned, next);
    }

    [TestMethod]
    public void ReturnTransferId_OneWithAnotherTakenSince_IsNotTakenAgain()
    {
        TransferPerformer performer = new(TimeProvider.System, _ => string.Empty);
        long returned = performer.TakeTransferId();
        long taken = performer.TakeTransferId();

        performer.ReturnTransferId(returned);
        long next = performer.TakeTransferId();

        Diagnostics.Assert("next id", taken + 1, next);
        Assert.AreEqual(taken + 1, next);
    }
}
