using Curl.Conformance.UnitProgram.Transport;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class EndedConnectionTests
{
    [TestMethod]
    public async Task Members_ReadTheEndAcceptWritesAndCountDisposals()
    {
        EndedConnection connection = new();

        int read = await connection.ReadAsync(new byte[4], CancellationToken.None);
        await connection.WriteAsync(new byte[] { 1 }, CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);
        await connection.DisposeAsync();
        await connection.DisposeAsync();

        Assert.AreEqual(0, read);
        Assert.AreEqual(2, connection.DisposeCount);
        Assert.IsFalse(connection.IsSecure);
        Assert.IsNull(connection.RemoteEndPoint);
    }
}
