using Curl.Api.Callbacks;
using Curl.Api.Codes;

namespace Curl.Engine;

/// <summary><see cref="ConnectOnlyConnection.Forget" />: a connection pool change lets go of the connection (upstream test3234, BL-6278).</summary>
[TestClass]
public sealed class ConnectOnlyConnectionForgetTests
{
    [TestMethod]
    public async Task Forget_ConnectionOpen_LosesItAtOnceAndClosesItWithTheNextClose()
    {
        ConnectOnlyConnection connection = new(() => true);
        ControlledConnection peer = new();
        await connection.OpenAsync(peer);

        bool forgot = connection.Forget();
        CurlCode send = (await connection.SendAsync(new byte[1], CancellationToken.None)).Result;
        bool disposedByForget = peer.IsDisposed;
        await connection.CloseAsync();

        Assert.IsTrue(forgot);
        Assert.AreEqual(CurlSocket.Bad, connection.Socket);
        Assert.AreEqual(CurlCode.UnsupportedProtocol, send);
        Assert.IsFalse(disposedByForget);
        Assert.IsTrue(peer.IsDisposed);
    }

    [TestMethod]
    public void Forget_NothingOpen_ForgetsNothing()
    {
        ConnectOnlyConnection connection = new(() => true);

        Assert.IsFalse(connection.Forget());
    }

    [TestMethod]
    public async Task OpenAsync_AfterAForget_ClosesTheForgottenConnectionsTooAndOnlyOnce()
    {
        ConnectOnlyConnection connection = new(() => true);
        ControlledConnection first = new(), second = new();
        await connection.OpenAsync(first);
        connection.Forget();
        await connection.OpenAsync(second);
        connection.Forget();

        await connection.CloseAsync();
        await connection.CloseAsync();

        Assert.IsTrue(first.IsDisposed);
        Assert.IsTrue(second.IsDisposed);
    }
}
