namespace Curl.Extension.Abstractions.Transfer;

public sealed partial class TransferHookingProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_WithAHookHoldingADpopKey_LendsItToTheOtherHooksBesideTheConnectorAndListener()
    {
        TransferHookServices created = UnusedTransferHookServices.Create();
        TransferHookServices services = new(created.Connector, created.Listener) { TransferConnector = UnusedTransferHookServices.Create().Connector };
        TokenHook hook = new();
        KeyHoldingHook keyHolder = new();

        await new TransferHooks([hook, keyHolder], services).Around(new HeaderRecordingHandler()).ExecuteAsync(ContextWith(new MemoryStream(), null, null));

        Assert.AreSame(keyHolder, hook.Services!.DpopKeySource);
        Assert.AreSame(services.Connector, hook.Services.Connector);
        Assert.AreSame(services.TransferConnector, hook.Services.TransferConnector);
        Assert.AreSame(services.Listener, hook.Services.Listener);
        Assert.IsNull(services.DpopKeySource);
    }

    [TestMethod]
    public async Task ExecuteAsync_AroundAHandlerThatRefusesEveryAuthorization_TellsTheHooksSoBesideTheConnectorAndListener()
    {
        TransferHookServices services = UnusedTransferHookServices.Create();
        TokenHook hook = new();

        await new TransferHooks([hook], services).Around(new AuthorizationRefusingHandler()).ExecuteAsync(ContextWith(new MemoryStream(), null, null));

        Assert.IsTrue(hook.Services!.HandlerRefusesAuthorization);
        Assert.IsNull(hook.Services.DpopKeySource);
        Assert.AreSame(services.Connector, hook.Services.Connector);
        Assert.IsFalse(services.HandlerRefusesAuthorization);
    }

    private sealed class AuthorizationRefusingHandler : IAuthorizationRefusingProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["r7ok"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(TransferResult.Success(0));
    }

    private sealed class KeyHoldingHook : IDpopKeySource
    {
        public ValueTask<IDpopKey?> ReadDpopKeyAsync(CancellationToken cancellationToken) => ValueTask.FromResult<IDpopKey?>(null);
    }
}
