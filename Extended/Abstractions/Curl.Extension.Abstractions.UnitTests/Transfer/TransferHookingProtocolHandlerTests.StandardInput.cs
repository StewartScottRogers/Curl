namespace Curl.Extension.Abstractions.Transfer;

public sealed partial class TransferHookingProtocolHandlerTests
{
    // BL-6735 (ADR-1633): the transfer's standard input reaches every hook, also when the services are copied to add the DPoP key or the refusal.
    [TestMethod]
    public async Task ExecuteAsync_WithAHookHoldingADpopKey_LendsTheStandardInputToTheOtherHooks()
    {
        using MemoryStream standardInput = new();
        TransferHookServices services = new(UnusedTransferHookServices.Create().Connector, UnusedTransferHookServices.Create().Listener) { StandardInput = standardInput };
        TokenHook hook = new();

        await new TransferHooks([hook, new KeyHoldingHook()], services).Around(new HeaderRecordingHandler()).ExecuteAsync(ContextWith(new MemoryStream(), null, null));

        Assert.AreSame(standardInput, hook.Services!.StandardInput);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutAHostStandardInput_LendsAnEmptyStream()
    {
        TransferHookServices services = UnusedTransferHookServices.Create();
        TokenHook hook = new();

        await new TransferHooks([hook], services).Around(new HeaderRecordingHandler()).ExecuteAsync(ContextWith(new MemoryStream(), null, null));

        Assert.AreSame(Stream.Null, hook.Services!.StandardInput);
    }
}
