using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Fitness finding STD-311: with <c>--cacert</c> the Schannel build names an untrusted root or an
/// incomplete chain before it names an expired certificate; "not time valid" is only for a chain
/// whose anchor is trusted. Measured against System32 curl 8.23.0 with an expired leaf.
/// </summary>
[TestClass]
public sealed class FitnessStd311Tests
{
    [TestMethod]
    [DataRow(X509ChainStatusFlags.NotTimeValid | X509ChainStatusFlags.UntrustedRoot)]
    [DataRow(X509ChainStatusFlags.NotTimeValid | X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.RevocationStatusUnknown)]
    public void SchannelCaCertificateFileChainError_ExpiredAndUntrusted_NamesTheUntrustedRoot(X509ChainStatusFlags status) =>
        Assert.AreEqual(
            "schannel: the certificate or certificate chain is based on an untrusted root",
            TlsFailureMessages.SchannelCaCertificateFileChainError(status));

    [TestMethod]
    public void SchannelCaCertificateFileChainError_ExpiredAndIncomplete_NamesTheIncompleteChain() =>
        Assert.AreEqual(
            "schannel: the certificate chain is incomplete",
            TlsFailureMessages.SchannelCaCertificateFileChainError(X509ChainStatusFlags.NotTimeValid | X509ChainStatusFlags.PartialChain));

    [TestMethod]
    public void SchannelCaCertificateFileChainError_ExpiredAndRevoked_NamesTheRevocation() =>
        Assert.AreEqual(
            TlsFailureMessages.SchannelChainRevoked,
            TlsFailureMessages.SchannelCaCertificateFileChainError(X509ChainStatusFlags.NotTimeValid | X509ChainStatusFlags.Revoked));

    [TestMethod]
    public void SchannelCaCertificateFileChainError_ExpiredWithTrustedAnchor_NamesTheTimeError() =>
        Assert.AreEqual(
            "schannel: this certificate or one of the certificates in the certificate chain is not time valid",
            TlsFailureMessages.SchannelCaCertificateFileChainError(X509ChainStatusFlags.NotTimeValid));
}

