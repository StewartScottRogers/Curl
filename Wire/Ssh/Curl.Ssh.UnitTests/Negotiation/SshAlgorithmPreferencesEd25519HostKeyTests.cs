using Curl.Ssh.Fakes;

namespace Curl.Ssh.Negotiation;

/// <summary>
/// Pins where <c>ssh-ed25519</c> is a host-key algorithm the client offers in its <c>KEXINIT</c>
/// (RFC 8709 section 4, RFC 4253 section 7.1): on libssh2 1.11.1 over OpenSSL, as upstream
/// curl 8.21.0's OpenSSL build does (BL-5279), and on Windows after every RSA name, so an
/// Ed25519-only server is reached there too (BL-6604, ADR-1589).
/// </summary>
[TestClass]
public sealed class SshAlgorithmPreferencesEd25519HostKeyTests
{
    private static readonly SshAlgorithmCatalogue EverythingImplemented = new(
        SshAlgorithmPreferences.Full.KeyExchange
            .Concat(SshAlgorithmPreferences.Full.ServerHostKey)
            .Concat(SshAlgorithmPreferences.Full.Cipher)
            .Concat(SshAlgorithmPreferences.Full.Mac)
            .Concat(["zlib", "zlib@openssh.com", "none"]));

    [TestMethod]
    public void ForClient_OpenSslReference_ListsSshEd25519AmongTheHostKeyAlgorithms()
    {
        SshKexInit kexInit = SshKexInit.ForClient(SshAlgorithmPreferences.OpenSslReference, EverythingImplemented, new RepeatingRandomSource(0));

        CollectionAssert.Contains(kexInit.ServerHostKey.ToArray(), "ssh-ed25519");
    }

    [TestMethod]
    public void HostKeysNeverAgreed_OpenSslReference_LeavesSshEd25519AgreeableSoItsKeyIsJudged()
    {
        SshAlgorithmPreferences preset = SshAlgorithmPreferences.OpenSslReference;

        Assert.IsFalse(preset.HostKeysNeverAgreed.Contains("ssh-ed25519"));
    }

    [TestMethod]
    public void ForClient_WindowsReference_ListsSshEd25519AfterEveryRsaName()
    {
        SshKexInit kexInit = SshKexInit.ForClient(SshAlgorithmPreferences.WindowsReference, EverythingImplemented, new RepeatingRandomSource(0));

        string[] hostKeys = [.. kexInit.ServerHostKey];
        CollectionAssert.AreEqual(new[] { "ssh-ed25519", "ssh-ed25519-cert-v01@openssh.com" }, hostKeys[^2..]);
        Assert.IsFalse(SshAlgorithmPreferences.WindowsReference.HostKeysNeverAgreed.Contains("ssh-ed25519"));
    }

    [TestMethod]
    public void NarrowHostKeysTo_SshEd25519OnWindows_IsSshEd25519Alone()
    {
        SshAlgorithmPreferences narrowed = SshAlgorithmPreferences.WindowsReference.NarrowHostKeysTo("ssh-ed25519");

        CollectionAssert.AreEqual(new[] { "ssh-ed25519" }, narrowed.ServerHostKey.ToArray());
    }
}
