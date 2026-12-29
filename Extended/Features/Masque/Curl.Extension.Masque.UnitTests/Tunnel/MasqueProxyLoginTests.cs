using System.Text;
using Curl.Extension.Masque.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Masque.Tunnel;

/// <summary>
/// Checks where a template's login goes: <c>Authorization</c> at first, and once more in
/// <c>Proxy-Authorization</c> over a new connection after a 407 that offers Basic (BL-7562, ADR-2032).
/// </summary>
[TestClass]
public sealed class MasqueProxyLoginTests
{
    private const string Login = "alice:s3cret";

    private const string UdpTemplate = "https://" + Login + "@proxy.example:4443/masque{?target_host,target_port}";

    private const string IpTemplate = "https://" + Login + "@proxy.example/ip{?target,ipproto}";

    private static readonly string Basic = "Basic " + Convert.ToBase64String(Encoding.ASCII.GetBytes(Login));

    [TestMethod]
    [DataRow("Proxy-Authenticate: Basic realm=\"proxy\"\r\nContent-Length: 0\r\n")]
    [DataRow("proxy-authenticate: basic\r\nConnection: close\r\nContent-Length: 6\r\n")]
    [DataRow("Proxy-Authenticate: Digest realm=\"a, b\", Basic realm=\"proxy\"\r\n")]
    [DataRow("Proxy-Authenticate: Negotiate\r\nProxy-Authenticate: Basic\r\n")]
    public async Task OpenAsync_407OfferingBasic_SendsTheLoginInProxyAuthorizationOverANewConnection(string fields)
    {
        var refused = Replying(Reply("407 Proxy Authentication Required", fields, "denied"));
        var accepted = Replying(MasqueProxyBytes.SwitchingProtocols("connect-udp"));

        var (result, connects) = await OpenAsync(UdpTemplate, MasqueTunnelKind.ConnectUdp, refused, accepted);

        Assert.IsNotNull(result.Channel, result.ErrorMessage);
        Assert.AreEqual(2, connects);
        Assert.IsTrue(refused.IsDisposed);
        Assert.IsFalse(accepted.IsDisposed);
        CollectionAssert.AreEqual(new[] { "Authorization: " + Basic }, LoginLines(refused));
        CollectionAssert.AreEqual(new[] { "Proxy-Authorization: " + Basic }, LoginLines(accepted));
        StringAssert.StartsWith(Sent(accepted), "GET https://proxy.example:4443/masque?target_host=192.0.2.1&target_port=443 HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task OpenAsync_ConnectIp407OfferingBasic_SendsTheLoginInProxyAuthorization()
    {
        var refused = Replying(Reply("407 Proxy Authentication Required", "Proxy-Authenticate: Basic\r\n"));
        var accepted = Replying(
            MasqueProxyBytes.SwitchingProtocols("connect-ip"),
            MasqueProxyBytes.Capsule(ConnectIpCapsuleCodec.AddressAssignType, 0x01, 0x04, 192, 0, 2, 9, 32));

        var (result, _) = await OpenAsync(IpTemplate, MasqueTunnelKind.ConnectIp, refused, accepted);

        Assert.IsNotNull(result.Channel, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "Proxy-Authorization: " + Basic }, LoginLines(accepted));
    }

    [TestMethod]
    [DataRow("407 Proxy Authentication Required", 407)]
    [DataRow("401 Unauthorized", 401)]
    public async Task OpenAsync_TheRetryIsRefused_FailsWithItsStatusAndNoThirdTry(string status, int code)
    {
        var challenge = "Proxy-Authenticate: Basic\r\n";
        var first = Replying(Reply("407 Proxy Authentication Required", challenge));
        var second = Replying(Reply(status, challenge));

        var (result, connects) = await OpenAsync(UdpTemplate, MasqueTunnelKind.ConnectUdp, first, second);

        AssertRefused(result, code);
        Assert.AreEqual(2, connects);
        Assert.IsTrue(second.IsDisposed);
    }

    [TestMethod]
    [DataRow("401 Unauthorized", "WWW-Authenticate: Basic\r\n", 401)]
    [DataRow("401 Unauthorized", "Proxy-Authenticate: Basic\r\n", 401)]
    [DataRow("407 Proxy Authentication Required", "", 407)]
    [DataRow("407 Proxy Authentication Required", "Proxy-Authenticate: Digest realm=\"x, Basic y\"\r\n", 407)]
    [DataRow("407 Proxy Authentication Required", "Proxy-Authenticate: Basically\r\n", 407)]
    [DataRow("407 Proxy Authentication Required", "WWW-Authenticate: Basic\r\n", 407)]
    public async Task OpenAsync_ARefusalThatAsksForNoBasicProxyLogin_IsNotRetried(string status, string fields, int code)
    {
        var refused = Replying(Reply(status, fields));

        var (result, connects) = await OpenAsync(UdpTemplate, MasqueTunnelKind.ConnectUdp, refused);

        AssertRefused(result, code);
        Assert.AreEqual(1, connects);
        CollectionAssert.AreEqual(new[] { "Authorization: " + Basic }, LoginLines(refused));
    }

    [TestMethod]
    public async Task OpenAsync_407ToATemplateWithoutALogin_IsNotRetried()
    {
        var refused = Replying(Reply("407 Proxy Authentication Required", "Proxy-Authenticate: Basic\r\n"));

        var (result, connects) = await OpenAsync(MasqueProxyBytes.UdpTemplate, MasqueTunnelKind.ConnectUdp, refused);

        AssertRefused(result, 407);
        Assert.AreEqual(1, connects);
    }

    [TestMethod]
    public async Task OpenAsync_TheProxyCannotBeReachedAgain_KeepsTheConnectorsExitCode()
    {
        var refused = Replying(Reply("407 Proxy Authentication Required", "Proxy-Authenticate: Basic\r\n"));

        var (result, _) = await OpenAsync(UdpTemplate, MasqueTunnelKind.ConnectUdp, refused);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("gone", result.ErrorMessage);
    }

    private static void AssertRefused(DatagramOpenResult result, int status)
    {
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual($"MASQUE proxy refused the connect-udp upgrade with status {status}", result.ErrorMessage);
    }

    private static byte[] Reply(string status, string fields, string body = "") =>
        Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\n{fields}\r\n{body}");

    private static ScriptedProxyConnection Replying(params byte[][] chunks)
    {
        var connection = new ScriptedProxyConnection();
        connection.Enqueue(chunks);
        return connection;
    }

    private static string Sent(ScriptedProxyConnection connection) => Encoding.ASCII.GetString(connection.Written);

    private static string[] LoginLines(ScriptedProxyConnection connection) =>
        [.. Sent(connection).Split("\r\n").Where(line => line.Contains("Authorization", StringComparison.Ordinal))];

    private static async Task<(DatagramOpenResult Result, int Connects)> OpenAsync(
        string template, MasqueTunnelKind kind, params ScriptedProxyConnection[] connections)
    {
        var connector = new QueuedConnector(connections);
        var result = await new MasqueDatagramConnector(connector, template, kind).OpenAsync("192.0.2.1", 443, CancellationToken.None);
        return (result, connector.Connects);
    }

    private sealed class QueuedConnector(ScriptedProxyConnection[] connections) : IConnector
    {
        public int Connects { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Assert.AreEqual("proxy.example", target.Host);
            return ValueTask.FromResult(Connects < connections.Length
                ? ConnectResult.Connected(connections[Connects++])
                : ConnectResult.Failed(CurlExitCode.CouldntConnect, "gone"));
        }
    }
}
