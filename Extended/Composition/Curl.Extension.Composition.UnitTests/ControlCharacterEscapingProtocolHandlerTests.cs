using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

[TestClass]
public sealed class ControlCharacterEscapingProtocolHandlerTests
{
    private static readonly ProtocolHandlerServices Services = new(null!, null!, null!, null!);

    [TestMethod]
    public async Task ExecuteAsync_FailureWithServerControlCharacters_EscapesBothMessages()
    {
        TransferResult failure = TransferResult.Failure(CurlExitCode.WeirdServerReply, "refused: \u001b[31m\r\nred", 3)
            with
        { WriteOutErrorMessage = "\a" };

        TransferResult result = await ControlCharacterEscapingProtocolHandler.Around(new ScriptedHandler(failure)).ExecuteAsync(null!);

        Assert.AreEqual("refused: \\x1B[31m\\x0D\\x0Ared", result.ErrorMessage);
        Assert.AreEqual("\\x07", result.WriteOutErrorMessage);
        Assert.AreEqual((CurlExitCode.WeirdServerReply, 3L), (result.ExitCode, result.BytesTransferred));
    }

    [TestMethod]
    public async Task ExecuteAsync_Success_KeepsNoMessage()
    {
        TransferResult result = await ControlCharacterEscapingProtocolHandler.Around(new ScriptedHandler(TransferResult.Success(5))).ExecuteAsync(null!);

        Assert.AreEqual(TransferResult.Success(5), result);
    }

    [TestMethod]
    public async Task Around_KeepsSchemesAuthorizationRefusalAndTheChainEnd()
    {
        ScriptedHandler plain = new(TransferResult.Success(0));
        RefusingHandler refusing = new(TransferResult.Success(0));

        IProtocolHandler wrapped = ControlCharacterEscapingProtocolHandler.Around(plain);
        await wrapped.TransferChainFinishedAsync(null!, TransferResult.Success(0));

        CollectionAssert.AreEqual(new[] { "x" }, wrapped.SupportedSchemes.ToArray());
        Assert.IsNotInstanceOfType<IAuthorizationRefusingProtocolHandler>(wrapped);
        Assert.IsInstanceOfType<IAuthorizationRefusingProtocolHandler>(ControlCharacterEscapingProtocolHandler.Around(refusing));
        Assert.AreEqual(1, plain.ChainsFinished);
    }

    [TestMethod]
    public void Create_EveryExtendedProtocolHandlerEscapesItsMessages()
    {
        foreach (IProtocolHandler handler in ExtendedProtocolHandlers.Create(Services))
        {
            Assert.IsInstanceOfType<ControlCharacterEscapingProtocolHandler>(handler);
        }
    }

    private class ScriptedHandler(TransferResult result) : IProtocolHandler
    {
        public int ChainsFinished { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["x"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(result);

        public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult chainResult)
        {
            ChainsFinished++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RefusingHandler(TransferResult result) : ScriptedHandler(result), IAuthorizationRefusingProtocolHandler;
}
