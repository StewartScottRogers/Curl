using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Share;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    public async Task Options_ShareChangedWithAConnectOnlyConnectionOpen_ForgetsTheConnectionAndClosesItWithTheHandle()
    {
        ControlledConnection peer = new();
        (IEasyTransfer easy, _) = CreateConnectOnlyEasy(ConnectResult.Connected(peer));
        await using IEasyTransfer handle = easy;
        IShareHandle share = new ManagedCurlEngine().CreateShare();
        easy.Options = ConnectOnlyTo("http://h:8080/x");
        await easy.PerformAsync(CancellationToken.None);
        long socketBefore = easy.Info.ActiveSocket;

        easy.Options = easy.Options with { Behaviour = easy.Options.Behaviour with { Share = share } };

        Assert.AreNotEqual(-1, socketBefore);
        Assert.AreEqual(-1, easy.Info.ActiveSocket);
        Assert.AreEqual(CurlCode.UnsupportedProtocol, (await easy.Connection.SendAsync(new byte[1], CancellationToken.None)).Result);
        Assert.IsFalse(peer.IsDisposed);
        await easy.DisposeAsync();
        Assert.IsTrue(peer.IsDisposed);
    }

    [TestMethod]
    public async Task Options_ShareNotChanged_KeepsTheConnectOnlyConnection()
    {
        ControlledConnection peer = new();
        (IEasyTransfer easy, _) = CreateConnectOnlyEasy(ConnectResult.Connected(peer));
        await using IEasyTransfer handle = easy;
        IShareHandle share = new ManagedCurlEngine().CreateShare();
        easy.Options = ConnectOnlyTo("http://h:8080/x") with { Behaviour = new Curl.Api.Options.Behaviour.EasyBehaviourOptions { Share = share } };
        await easy.PerformAsync(CancellationToken.None);

        easy.Options = easy.Options with { Network = easy.Options.Network with { Url = "http://h:8080/y" } };

        Assert.AreNotEqual(-1, easy.Info.ActiveSocket);
        Assert.AreEqual(CurlCode.Ok, (await easy.Connection.SendAsync(new byte[1], CancellationToken.None)).Result);
    }
}
