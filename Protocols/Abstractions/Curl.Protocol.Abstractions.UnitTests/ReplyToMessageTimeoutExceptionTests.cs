namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins the two messages of a stalled mail conversation (STD-515): <c>server response timeout</c> for every wait but
/// the reply to the sent message, which curl 8.24.0 ends with <c>Timeout was reached</c>.
/// </summary>
[TestClass]
public sealed class ReplyToMessageTimeoutExceptionTests
{
    [TestMethod]
    public void ServerResponseTimeoutException_Default_SaysServerResponseTimeout() =>
        Assert.AreEqual("server response timeout", new ServerResponseTimeoutException().Message);

    [TestMethod]
    public void ReplyToMessageTimeoutException_Default_SaysTimeoutWasReachedAndIsAServerResponseTimeout()
    {
        var exception = new ReplyToMessageTimeoutException();

        Assert.AreEqual("Timeout was reached", exception.Message);
        Assert.IsInstanceOfType<ServerResponseTimeoutException>(exception);
    }
}
