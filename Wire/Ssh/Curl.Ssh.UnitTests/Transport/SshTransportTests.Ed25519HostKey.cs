using Curl.Ssh.Fakes;
using Curl.Ssh.KeyExchange;
using Curl.Ssh.Negotiation;
using Curl.Testing;

namespace Curl.Ssh.Transport;

public sealed partial class SshTransportTests
{
    [TestMethod]
    public async Task ExchangeKeysAsync_WindowsPresetAgainstAnEd25519OnlyServer_AgreesSshEd25519AndVerifiesItsSignature()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        SshKexInit server = SshServerScript.OpenSshKexInit(kexInit => kexInit with
        {
            KeyExchange = ["diffie-hellman-group14-sha256", StrictServer],
            ServerHostKey = ["ssh-ed25519"],
        });
        ScriptedExchange run = Script(
            "diffie-hellman-group14-sha256", TestHostKey.Ed25519(), serverKexInit: server, preferences: SshAlgorithmPreferences.WindowsReference);
        diagnostics.Arrange("preset", "WindowsReference");
        diagnostics.Arrange("server host keys", "ssh-ed25519 alone, as ssh-keygen -t ed25519 gives a server (BL-6604)");

        SshKeyExchangeResult result;
        using (diagnostics.Phase("key exchange"))
        {
            result = await ExchangeAsync(run);
        }

        diagnostics.Act("host key algorithm", result.Algorithms.ServerHostKey);
        diagnostics.Assert("host key algorithm", "ssh-ed25519", result.Algorithms.ServerHostKey);
        diagnostics.Diff("exchange hash against the test server's", run.Server.ExchangeHash, result.ExchangeHash);
        Assert.AreEqual("ssh-ed25519", result.Algorithms.ServerHostKey);
        CollectionAssert.AreEqual(run.Server.ExchangeHash, result.ExchangeHash);
    }

    [TestMethod]
    public async Task NegotiateAlgorithmsAsync_WindowsPresetAgainstAServerWithRsaAndEd25519Keys_StillAgreesRsa()
    {
        SshKexInit server = SshServerScript.OpenSshKexInit(kexInit => kexInit with { ServerHostKey = ["ssh-ed25519", "rsa-sha2-512"] });
        byte[] serverBytes = new SshServerScript().Line("SSH-2.0-OpenSSH_9.7").KexInit(server).Bytes;
        SshTransport transport = new(new ScriptedConnection(serverBytes), SshAlgorithmPreferences.WindowsReference, EverythingImplemented, new RepeatingRandomSource(0), new SystemSshEphemeralKeySource());
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server host keys", "ssh-ed25519 then rsa-sha2-512");

        SshNegotiatedHandshake handshake = await transport.NegotiateAlgorithmsAsync(CancellationToken.None);

        diagnostics.Assert("server host key", "rsa-sha2-512", handshake.Algorithms.ServerHostKey);
        Assert.AreEqual("rsa-sha2-512", handshake.Algorithms.ServerHostKey);
    }
}
