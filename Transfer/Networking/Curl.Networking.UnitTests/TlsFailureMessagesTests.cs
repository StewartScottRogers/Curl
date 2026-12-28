using System.ComponentModel;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// <see cref="TlsFailureMessages" /> from recorded exceptions and chains built here, so
/// both builds' text is pinned on every platform: the measured lines ADR-0009 records,
/// and the rule it gives for the cases it did not measure.
/// </summary>
[TestClass]
public sealed partial class TlsFailureMessagesTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void SchannelSslConnectError_WithTheMeasuredSecurityStatus_IsTheMeasuredLine()
    {
        var exception = new AuthenticationException(
            "Authentication failed, see inner exception.",
            new Win32Exception(unchecked((int)0x80090302), "The function requested is not supported"));

        Diagnostics.Arrange("exception", "AuthenticationException over Win32Exception 0x80090302 'The function requested is not supported'");

        var message = TlsFailureMessages.SchannelSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message",
            "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported",
            message);

        Assert.AreEqual(
            "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported",
            message);
    }

    [TestMethod]
    public void SchannelSslConnectError_UnsupportedFunctionWhenOfferingOnlyVersionsBelowTls12_IsTheMeasuredHandshakeNotReceivedLine()
    {
        // curl 8.21.0 (Schannel) --tlsv1.1 --tls-max 1.1 against a TLS 1.2 server, 2026-09-28 (BL-502).
        var exception = new AuthenticationException(
            "Authentication failed, see inner exception.",
            new Win32Exception(unchecked((int)0x80090302), "The function requested is not supported"));

        Diagnostics.Arrange("exception", "AuthenticationException over Win32Exception 0x80090302");
        Diagnostics.Arrange("offersOnlyVersionsBelowTls12", true);

        var message = TlsFailureMessages.SchannelSslConnectError(exception, offersOnlyVersionsBelowTls12: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: failed to receive handshake, SSL/TLS connection failed", message);

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", message);
    }

    [TestMethod]
    public void SchannelSslConnectError_ServerRefusalWhenOfferingOnlyVersionsBelowTls12_IsTheMeasuredHandshakeNotReceivedLine()
    {
        // curl 8.21.0 (Schannel) --tls-max 1.1 against a TLS 1.2 server, 2026-09-28 (BL-502).
        var exception = new AuthenticationException(
            "Authentication failed because the remote party sent a TLS alert: 'ProtocolVersion'.",
            new Win32Exception(unchecked((int)0x80090326), "The message received was unexpected or badly formatted."));

        Diagnostics.Arrange("exception", "AuthenticationException over Win32Exception 0x80090326, TLS alert 'ProtocolVersion'");
        Diagnostics.Arrange("offersOnlyVersionsBelowTls12", true);

        var message = TlsFailureMessages.SchannelSslConnectError(exception, offersOnlyVersionsBelowTls12: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: failed to receive handshake, SSL/TLS connection failed", message);

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", message);
    }

    [TestMethod]
    public void SchannelSslConnectError_IllegalMessage_IsCurlsFatalAlertTextNotTheSystemText()
    {
        // curl 8.22.0 (Schannel), BL-3235's tls12-server-tls13only and badssl cases: schannel.c replaces the text.
        var exception = new AuthenticationException(
            "Authentication failed because the remote party sent a TLS alert: 'HandshakeFailure'.",
            new Win32Exception(unchecked((int)0x80090326), "The message received was unexpected or badly formatted."));

        Diagnostics.Arrange("exception", "AuthenticationException over Win32Exception 0x80090326");

        var message = TlsFailureMessages.SchannelSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", SchannelFatalAlertReceived, message);

        Assert.AreEqual(SchannelFatalAlertReceived, message);
    }

    [TestMethod]
    [DataRow(TlsVersion.Tls12, "ProtocolVersion", 0x80090326u, "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported")]
    [DataRow(TlsVersion.Tls12, "HandshakeFailure", 0x80090326u, SchannelFatalAlertReceived)]
    [DataRow(TlsVersion.Tls12, "ProtocolVersion", 0x80090302u, "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported")]
    [DataRow(TlsVersion.Tls12, "ProtocolVersion", 0x80090327u, "schannel: next InitializeSecurityContext failed: SEC_E_CERT_UNKNOWN (0x80090327) - text")]
    [DataRow(TlsVersion.SystemDefault, "ProtocolVersion", 0x80090326u, SchannelUnsupportedFunction)]
    [DataRow(TlsVersion.Tls13, "ProtocolVersion", 0x80090326u, SchannelUnsupportedFunction)]
    [DataRow(TlsVersion.Tls11, "ProtocolVersion", 0x80090326u, SchannelHandshakeNotReceived)]
    [DataRow(TlsVersion.Tls10, "HandshakeFailure", 0x80090326u, SchannelHandshakeNotReceived)]
    public void SchannelSslConnectError_ByCeilingAndAlert_IsTheLineSchannelsCurlPrints(TlsVersion maximumVersion, string alert, uint securityStatus, string expected)
    {
        var text = securityStatus == 0x80090302u ? "The function requested is not supported" : "text";
        var exception = new AuthenticationException(
            $"Authentication failed because the remote party sent a TLS alert: '{alert}'.",
            new Win32Exception(unchecked((int)securityStatus), text));

        Diagnostics.Arrange("maximumVersion, alert, status", $"{maximumVersion}, {alert}, 0x{securityStatus:X8}");

        var message = TlsFailureMessages.SchannelSslConnectError(exception, maximumVersion);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    public void SchannelSslConnectError_IllegalMessageWithoutAnAuthenticationExceptionUnderATls12Ceiling_IsCurlsFatalAlertText()
    {
        var exception = new IOException("TLS alert: 'ProtocolVersion'", new Win32Exception(unchecked((int)0x80090326), "text"));

        Diagnostics.Arrange("exception", "IOException over Win32Exception 0x80090326");

        var message = TlsFailureMessages.SchannelSslConnectError(exception, TlsVersion.Tls12);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", SchannelFatalAlertReceived, message);

        Assert.AreEqual(SchannelFatalAlertReceived, message);
    }

    [TestMethod]
    public void SchannelSslConnectError_SocketErrorWhenOfferingOnlyVersionsBelowTls12_IsTheRecvFailure()
    {
        Diagnostics.Arrange("socket error", SocketError.ConnectionReset);
        Diagnostics.Arrange("offersOnlyVersionsBelowTls12", true);

        var message = TlsFailureMessages.SchannelSslConnectError(
            ResetDuringHandshake(SocketError.ConnectionReset), offersOnlyVersionsBelowTls12: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "Recv failure: Connection was reset", message);

        Assert.AreEqual("Recv failure: Connection was reset", message);
    }

    [TestMethod]
    public void OpenSslSslConnectError_NoProtocolsAvailable_IsTheMeasuredLine()
    {
        // curl 8.18.0 (OpenSSL 3.5.5, Ubuntu) --tls-max 1.1 and --tlsv1.0 --tls-max 1.0, 2026-09-28 (BL-502);
        // SslStream on the same OpenSSL throws this chain for a TLS 1.0/1.1-only client.
        var exception = new AuthenticationException(
            "Authentication failed, see inner exception.",
            new InvalidOperationException(
                "SSL Handshake failed with OpenSSL error - SSL_ERROR_SSL.",
                new CryptographicException("error:0A0000BF:SSL routines::no protocols available")));

        Diagnostics.Arrange("innermost exception", "error:0A0000BF:SSL routines::no protocols available");

        var message = TlsFailureMessages.OpenSslSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "TLS connect error: error:0A0000BF:SSL routines::no protocols available", message);

        Assert.AreEqual("TLS connect error: error:0A0000BF:SSL routines::no protocols available", message);
    }

    [TestMethod]
    public void SchannelSslConnectError_WithASecurityStatusCurlDoesNotName_SaysUnknownError()
    {
        var exception = new AuthenticationException(
            "Authentication failed, see inner exception.",
            new Win32Exception(unchecked((int)0x8009035D), "Some status."));

        Diagnostics.Arrange("exception", "AuthenticationException over Win32Exception 0x8009035D 'Some status.'");

        var message = TlsFailureMessages.SchannelSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "schannel: next InitializeSecurityContext failed: Unknown error (0x8009035d) - Some status.", message);

        Assert.AreEqual("schannel: next InitializeSecurityContext failed: Unknown error (0x8009035d) - Some status.", message);
    }

    [TestMethod]
    public void SchannelSslConnectError_WhenTheServerClosesMidHandshake_IsTheMeasuredHandshakeNotReceivedLine()
    {
        Diagnostics.Arrange("exception", "IOException 'Received an unexpected EOF or 0 bytes from the transport stream.'");

        var message = TlsFailureMessages.SchannelSslConnectError(
            new IOException("Received an unexpected EOF or 0 bytes from the transport stream."));

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: failed to receive handshake, SSL/TLS connection failed", message);

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", message);
    }

    [TestMethod]
    public void OpenSslSslConnectError_WithTheMeasuredOpenSslErrorString_IsTheMeasuredLine()
    {
        var exception = new AuthenticationException(
            "Authentication failed, see inner exception.",
            new InvalidOperationException(
                "SSL Handshake failed with OpenSSL error - SSL_ERROR_SSL.",
                new CryptographicException("error:0A00042E:SSL routines::tlsv1 alert protocol version")));

        Diagnostics.Arrange("innermost exception", "error:0A00042E:SSL routines::tlsv1 alert protocol version");

        var message = TlsFailureMessages.OpenSslSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "TLS connect error: error:0A00042E:SSL routines::tlsv1 alert protocol version", message);

        Assert.AreEqual("TLS connect error: error:0A00042E:SSL routines::tlsv1 alert protocol version", message);
    }

    // What SslStream throws when the server closes after the ClientHello (BL-150).
    [TestMethod]
    public void OpenSslSslConnectError_WhenTheServerClosesMidHandshake_IsTheMeasuredUnexpectedEofLine()
    {
        var exception = new IOException("Received an unexpected EOF or 0 bytes from the transport stream.");

        Diagnostics.Arrange("exception", "IOException 'Received an unexpected EOF or 0 bytes from the transport stream.'");

        var message = TlsFailureMessages.OpenSslSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "TLS connect error: error:0A000126:SSL routines::unexpected eof while reading", message);

        Assert.AreEqual("TLS connect error: error:0A000126:SSL routines::unexpected eof while reading", message);
    }

    [TestMethod]
    public void OpenSslSslConnectError_WithNoOpenSslErrorStringAndNoEndOfStream_UsesTheInnermostMessage()
    {
        var exception = new AuthenticationException(
            "Authentication failed, see inner exception.",
            new InvalidOperationException("Some failure."));

        Diagnostics.Arrange("innermost exception", "Some failure.");

        var message = TlsFailureMessages.OpenSslSslConnectError(exception);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "TLS connect error: Some failure.", message);

        Assert.AreEqual("TLS connect error: Some failure.", message);
    }

    // BL-369: what SslStream throws when the server resets the connection mid-handshake,
    // measured against curl 8.21.0 in each build.
    [TestMethod]
    [DataRow(SocketError.ConnectionReset, "Recv failure: Connection was reset")]
    [DataRow(SocketError.ConnectionAborted, "Recv failure: Connection was aborted")]
    public void SchannelSslConnectError_WhenTheServerResetsMidHandshake_IsTheMeasuredRecvFailureLine(
        SocketError socketError,
        string expected)
    {
        Diagnostics.Arrange("socket error", socketError);

        var message = TlsFailureMessages.SchannelSslConnectError(ResetDuringHandshake(socketError));

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    public void OpenSslSslConnectError_WhenTheServerResetsMidHandshake_IsTheMeasuredRecvFailureLine()
    {
        Diagnostics.Arrange("socket error", SocketError.ConnectionReset);

        var message = TlsFailureMessages.OpenSslSslConnectError(ResetDuringHandshake(SocketError.ConnectionReset));

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "Recv failure: Connection reset by peer", message);

        Assert.AreEqual("Recv failure: Connection reset by peer", message);
    }

    [TestMethod]
    [DataRow(SchannelBuild)]
    [DataRow(OpenSslBuild)]
    public void SslConnectError_WithASocketErrorCurlIsNotMeasuredFor_UsesTheSocketErrorsOwnMessage(bool schannelBuild)
    {
        var exception = ResetDuringHandshake(SocketError.NetworkDown);

        Diagnostics.Arrange("socket error, Schannel build", $"{SocketError.NetworkDown}, {schannelBuild}");

        var message = schannelBuild
            ? TlsFailureMessages.SchannelSslConnectError(exception)
            : TlsFailureMessages.OpenSslSslConnectError(exception);

        // The socket error's own message is operating system text, so only its prefix is printed.
        Diagnostics.Act("message starts with 'Recv failure: '", message.StartsWith("Recv failure: ", StringComparison.Ordinal));
        Diagnostics.Assert("message starts with 'Recv failure: '", true, message.StartsWith("Recv failure: ", StringComparison.Ordinal));

        Assert.AreEqual($"Recv failure: {new SocketException((int)SocketError.NetworkDown).Message}", message);
    }

    private const bool SchannelBuild = true;

    private const bool OpenSslBuild = false;

    private static IOException ResetDuringHandshake(SocketError socketError) =>
        new("Unable to read data from the transport connection.", new SocketException((int)socketError));

    [TestMethod]
    [DataRow(false, "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.")]
    [DataRow(true, "schannel: the certificate or certificate chain is based on an untrusted root")]
    public void SchannelPeerFailedVerification_WithChainErrors_IsTheMeasuredLineForTheTrustStore(bool hasCaCertificateFile, string expected)
    {
        Diagnostics.Arrange(
            "errors, host, has CA certificate file",
            $"{SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch}, localhost, {hasCaCertificateFile}");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch,
            null,
            "localhost",
            hasCaCertificateFile);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    [DataRow("wrong.host.badssl.com")]
    [DataRow("140.82.112.4")]
    public void SchannelPeerFailedVerification_WithOnlyANameMismatchAndNoCaCertificateFile_IsTheMeasuredWrongPrincipalLine(string targetHost)
    {
        Diagnostics.Arrange("errors, host, has CA certificate file", $"{SslPolicyErrors.RemoteCertificateNameMismatch}, {targetHost}, False");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, null, targetHost, hasCaCertificateFile: false);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message",
            "schannel: SNI or certificate check failed: SEC_E_WRONG_PRINCIPAL (0x80090322) - The target principal name is incorrect.",
            message);

        Assert.AreEqual(
            "schannel: SNI or certificate check failed: SEC_E_WRONG_PRINCIPAL (0x80090322) - The target principal name is incorrect.",
            message);
    }

    [TestMethod]
    public void SchannelPeerFailedVerification_WithOnlyANameMismatchOnAHostNameAndACaCertificateFile_IsTheMeasuredCertGetNameStringLine()
    {
        using var chain = BuildLeafChain(null);

        Diagnostics.Arrange("errors, host, has CA certificate file", $"{SslPolicyErrors.RemoteCertificateNameMismatch}, other, True");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, "other", hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message",
            "schannel: CertGetNameString() failed to match connection hostname (other) against server certificate names",
            message);

        Assert.AreEqual(
            "schannel: CertGetNameString() failed to match connection hostname (other) against server certificate names",
            message);
    }

    [TestMethod]
    [DataRow("127.0.0.1")]
    [DataRow("::1")]
    public void SchannelPeerFailedVerification_WithOnlyANameMismatchOnAnIpAddressAgainstNoAlternativeNames_IsTheMeasuredCertFindExtensionLine(
        string targetHost)
    {
        using var chain = BuildLeafChain(null);

        Diagnostics.Arrange("errors, host, has CA certificate file", $"{SslPolicyErrors.RemoteCertificateNameMismatch}, {targetHost}, True");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, targetHost, hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: CertFindExtension() returned no extension.", message);

        Assert.AreEqual("schannel: CertFindExtension() returned no extension.", message);
    }

    [TestMethod]
    [DataRow("127.0.0.1")]
    [DataRow("::1")]
    public void SchannelPeerFailedVerification_WithOnlyANameMismatchOnAnIpAddressAgainstAlternativeNames_IsLibcurlsExit60Text(
        string targetHost)
    {
        using var chain = BuildLeafChain(names => names.AddIpAddress(IPAddress.Parse("10.9.9.9")));

        Diagnostics.Arrange("errors, host, has CA certificate file", $"{SslPolicyErrors.RemoteCertificateNameMismatch}, {targetHost}, True");
        Diagnostics.Arrange("alternative names", "IP 10.9.9.9");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, targetHost, hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("exit code, message", $"60, {LibcurlExit60Text}", $"{(int)CurlExitCode.PeerFailedVerification}, {message}");

        Assert.AreEqual(60, (int)CurlExitCode.PeerFailedVerification);
        Assert.AreEqual(LibcurlExit60Text, message);
    }

    /// <summary>
    /// curl_easy_strerror's text for <see cref="CurlExitCode.PeerFailedVerification" />
    /// (60, CURLE_PEER_FAILED_VERIFICATION) in lib/strerror.c.
    /// </summary>
    private const string LibcurlExit60Text = "SSL peer certificate or SSH remote key was not OK";

    [TestMethod]
    [DataRow("localhost", "hostname 'localhost'")]
    [DataRow("10.1.2.3", "IPv4 address '10.1.2.3'")]
    [DataRow("fd00::1", "IPv6 address '[fd00::1]'")]
    public void OpenSslPeerFailedVerification_WithANameMismatchAgainstDnsAlternativeNames_IsTheMeasuredNoAlternativeNameLine(
        string targetHost,
        string target)
    {
        using var chain = BuildLeafChain(names =>
        {
            names.AddDnsName("foo.test");
            names.AddDnsName("bar.test");
        });

        Diagnostics.Arrange("host", targetHost);
        Diagnostics.Arrange("alternative names", "DNS foo.test, DNS bar.test");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, targetHost);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", $"SSL: no alternative certificate subject name matches target {target}", message);

        Assert.AreEqual($"SSL: no alternative certificate subject name matches target {target}", message);
    }

    [TestMethod]
    [DataRow("localhost", "hostname 'localhost'")]
    [DataRow("10.1.2.3", "IPv4 address '10.1.2.3'")]
    [DataRow("fd00::1", "IPv6 address '[fd00::1]'")]
    public void OpenSslPeerFailedVerification_WithANameMismatchAgainstIpAlternativeNames_IsTheMeasuredNoAlternativeNameLine(
        string targetHost,
        string target)
    {
        using var chain = BuildLeafChain(names =>
        {
            names.AddIpAddress(IPAddress.Parse("10.9.9.9"));
            names.AddIpAddress(IPAddress.Parse("fd00::9"));
        });

        Diagnostics.Arrange("host", targetHost);
        Diagnostics.Arrange("alternative names", "IP 10.9.9.9, IP fd00::9");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, targetHost);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", $"SSL: no alternative certificate subject name matches target {target}", message);

        Assert.AreEqual($"SSL: no alternative certificate subject name matches target {target}", message);
    }

    [TestMethod]
    [DataRow("otherhost", "hostname", "otherhost")]
    [DataRow("10.1.2.3", "IPv4 address", "10.1.2.3")]
    [DataRow("fd00::1", "IPv6 address", "[fd00::1]")]
    public void OpenSslPeerFailedVerification_WithANameMismatchAgainstNoAlternativeNames_NamesTheKindOfTarget(
        string targetHost,
        string kind,
        string shownHost)
    {
        using var chain = BuildLeafChain(null);

        Diagnostics.Arrange("host", targetHost);
        Diagnostics.Arrange("alternative names", "none");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, targetHost);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", $"SSL: no alternative certificate subject name matches target {kind} '{shownHost}'", message);

        Assert.AreEqual($"SSL: no alternative certificate subject name matches target {kind} '{shownHost}'", message);
    }

    // Since curl 8.24.0 curl never matches the common name, even when subjectAltName names no DNS name and no IP address.
    [TestMethod]
    public void OpenSslPeerFailedVerification_WithANameMismatchAgainstOnlyAnEmailAlternativeName_HasNoMatchingAlternativeName()
    {
        using var chain = BuildLeafChain(names => names.AddEmailAddress("someone@example.test"));

        Diagnostics.Arrange("host", "otherhost");
        Diagnostics.Arrange("alternative names", "email someone@example.test");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, "otherhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "SSL: no alternative certificate subject name matches target hostname 'otherhost'", message);

        Assert.AreEqual("SSL: no alternative certificate subject name matches target hostname 'otherhost'", message);
    }

    // AF-0031, BL-6745: the line names neither the certificate's subject nor its issuer.
    [TestMethod]
    public void OpenSslPeerFailedVerification_WithANameMismatchOnAnIssuedCertificate_NamesTheTargetOnly()
    {
        using var authority = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var leaf = CreateLeaf(authority);
        using var chain = CreateTrustingChain(authority);
        chain.Build(leaf);

        Diagnostics.Arrange("certificates", "leaf CN=localhost issued by CN=Test Authority");
        Diagnostics.Arrange("host", "otherhost");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNameMismatch, chain, "otherhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "SSL: no alternative certificate subject name matches target hostname 'otherhost'", message);

        Assert.AreEqual("SSL: no alternative certificate subject name matches target hostname 'otherhost'", message);
    }

    // BL-150, measured: an untrusted or expired certificate that also names another host
    // is reported by its name.
    [TestMethod]
    public void OpenSslPeerFailedVerification_WithChainErrorsAndANameMismatch_ReportsTheNameMismatch()
    {
        using var chain = BuildLeafChain(null);

        Diagnostics.Arrange(
            "errors, host",
            $"{SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch}, other");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch, chain, "other");

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "SSL: no alternative certificate subject name matches target hostname 'other'", message);

        Assert.AreEqual("SSL: no alternative certificate subject name matches target hostname 'other'", message);
    }

    [TestMethod]
    public void OpenSslPeerFailedVerification_WithNoChain_ReportsVerifyResult20()
    {
        Diagnostics.Arrange("errors, chain, host", $"{SslPolicyErrors.RemoteCertificateNotAvailable}, none, localhost");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateNotAvailable, null, "localhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)", message);

        Assert.AreEqual("SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)", message);
    }

    [TestMethod]
    public void OpenSslPeerFailedVerification_WithAChainEndingInAnUntrustedSelfSignedAuthority_ReportsVerifyResult19()
    {
        using var authority = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var leaf = CreateLeaf(authority);
        using var chain = CreateChain();
        chain.ChainPolicy.ExtraStore.Add(authority);
        chain.Build(leaf);

        Diagnostics.Arrange("chain", "leaf CN=localhost, untrusted self-signed authority in the extra store");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "SSL certificate OpenSSL verify result: self-signed certificate in certificate chain (19)", message);

        Assert.AreEqual("SSL certificate OpenSSL verify result: self-signed certificate in certificate chain (19)", message);
    }

    [TestMethod]
    public void OpenSslPeerFailedVerification_WithAChainMissingItsIssuer_ReportsVerifyResult20()
    {
        using var authority = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var leaf = CreateLeaf(authority);
        using var chain = CreateChain();
        chain.Build(leaf);

        Diagnostics.Arrange("chain", "leaf CN=localhost, issuer unavailable");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)", message);

        Assert.AreEqual("SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)", message);
    }

    [TestMethod]
    public void OpenSslPeerFailedVerification_WithATrustedButExpiredCertificate_ReportsVerifyResult10()
    {
        using var expired = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-5));
        using var chain = CreateTrustingChain(expired);
        chain.Build(expired);

        Diagnostics.Arrange("certificate", "trusted self-signed, expired 5 days ago");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "SSL certificate OpenSSL verify result: certificate has expired (10)", message);

        Assert.AreEqual("SSL certificate OpenSSL verify result: certificate has expired (10)", message);
    }

    [TestMethod]
    public void OpenSslPeerFailedVerification_WithATrustedButNotYetValidCertificate_ReportsVerifyResult9()
    {
        using var notYetValid = CreateAuthority(DateTimeOffset.UtcNow.AddDays(5), DateTimeOffset.UtcNow.AddDays(10));
        using var chain = CreateTrustingChain(notYetValid);
        chain.Build(notYetValid);

        Diagnostics.Arrange("certificate", "trusted self-signed, valid from 5 days ahead");

        var message = TlsFailureMessages.OpenSslPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost");

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "SSL certificate OpenSSL verify result: certificate is not yet valid (9)", message);

        Assert.AreEqual("SSL certificate OpenSSL verify result: certificate is not yet valid (9)", message);
    }

    [TestMethod]
    public void SchannelPeerFailedVerification_WithACaCertificateFileAndAnExpiredTrustedCertificate_IsTheMeasuredNotTimeValidLine()
    {
        using var expired = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-5));
        using var chain = CreateTrustingChain(expired);
        chain.Build(expired);

        Diagnostics.Arrange("certificate, has CA certificate file", "trusted self-signed, expired 5 days ago, True");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message",
            "schannel: this certificate or one of the certificates in the certificate chain is not time valid",
            message);

        Assert.AreEqual(
            "schannel: this certificate or one of the certificates in the certificate chain is not time valid", message);
    }

    [TestMethod]
    public void SchannelPeerFailedVerification_WithACaCertificateFileAndAChainMissingItsIssuer_IsTheMeasuredIncompleteLine()
    {
        using var authority = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var leaf = CreateLeaf(authority);
        using var chain = CreateChain();
        chain.Build(leaf);

        Diagnostics.Arrange("chain, has CA certificate file", "leaf CN=localhost, issuer unavailable, True");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: the certificate chain is incomplete", message);

        Assert.AreEqual("schannel: the certificate chain is incomplete", message);
    }

    [TestMethod]
    public void SchannelPeerFailedVerification_WithACaCertificateFileAndATrustedChainOfUnknownRevocationStatus_IsTheMeasuredRevocationLine()
    {
        using var authority = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var leaf = CreateLeaf(authority);
        using var chain = CreateTrustingChain(authority);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
        chain.Build(leaf);

        Diagnostics.Arrange("chain, revocation mode, has CA certificate file", "trusted, Online, True");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: the revocation status is unknown", message);

        Assert.AreEqual("schannel: the revocation status is unknown", message);
    }

    // curl checks an untrusted root before the revocation status.
    [TestMethod]
    public void SchannelPeerFailedVerification_WithACaCertificateFileAndAnUntrustedChainOfUnknownRevocationStatus_IsTheUntrustedRootLine()
    {
        using var authority = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var leaf = CreateLeaf(authority);
        using var chain = CreateChain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
        chain.ChainPolicy.ExtraStore.Add(authority);
        chain.Build(leaf);

        Diagnostics.Arrange("chain, revocation mode, has CA certificate file", "untrusted, Online, True");

        var message = TlsFailureMessages.SchannelPeerFailedVerification(
            SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", hasCaCertificateFile: true);

        Diagnostics.Act("message", message);
        Diagnostics.Assert(
            "message", "schannel: the certificate or certificate chain is based on an untrusted root", message);

        Assert.AreEqual("schannel: the certificate or certificate chain is based on an untrusted root", message);
    }

    [TestMethod]
    public void IsSchannelCertificateExpired_WithATrustedButExpiredCertificate_IsTrue()
    {
        using var expired = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-5));
        using var chain = CreateTrustingChain(expired);
        chain.Build(expired);

        Diagnostics.Arrange("errors, certificate", $"{SslPolicyErrors.RemoteCertificateChainErrors}, trusted, expired 5 days ago");

        var isExpired = TlsFailureMessages.IsSchannelCertificateExpired(SslPolicyErrors.RemoteCertificateChainErrors, chain);

        Diagnostics.Act("is expired", isExpired);
        Diagnostics.Assert("is expired", true, isExpired);

        Assert.IsTrue(TlsFailureMessages.IsSchannelCertificateExpired(SslPolicyErrors.RemoteCertificateChainErrors, chain));
    }

    [TestMethod]
    public void IsSchannelCertificateExpired_WithAnExpiredCertificateNamingAnotherHost_IsFalse()
    {
        using var expired = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-5));
        using var chain = CreateTrustingChain(expired);
        chain.Build(expired);

        var errors = SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch;
        Diagnostics.Arrange("errors, certificate", $"{errors}, trusted, expired 5 days ago");

        var isExpired = TlsFailureMessages.IsSchannelCertificateExpired(errors, chain);

        Diagnostics.Act("is expired", isExpired);
        Diagnostics.Assert("is expired", false, isExpired);

        Assert.IsFalse(TlsFailureMessages.IsSchannelCertificateExpired(
            SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch, chain));
    }

    [TestMethod]
    public void IsSchannelCertificateExpired_WithAnUntrustedExpiredCertificate_IsFalse()
    {
        using var expired = CreateAuthority(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-5));
        using var chain = CreateChain();
        chain.Build(expired);

        Diagnostics.Arrange("errors, certificate", $"{SslPolicyErrors.RemoteCertificateChainErrors}, untrusted, expired 5 days ago");

        var isExpired = TlsFailureMessages.IsSchannelCertificateExpired(SslPolicyErrors.RemoteCertificateChainErrors, chain);

        Diagnostics.Act("is expired", isExpired);
        Diagnostics.Assert("is expired", false, isExpired);

        Assert.IsFalse(TlsFailureMessages.IsSchannelCertificateExpired(SslPolicyErrors.RemoteCertificateChainErrors, chain));
    }

    [TestMethod]
    public void IsSchannelCertificateExpired_WithNoChain_IsFalse()
    {
        Diagnostics.Arrange("errors, chain", $"{SslPolicyErrors.RemoteCertificateChainErrors}, none");

        var isExpired = TlsFailureMessages.IsSchannelCertificateExpired(SslPolicyErrors.RemoteCertificateChainErrors, null);

        Diagnostics.Act("is expired", isExpired);
        Diagnostics.Assert("is expired", false, isExpired);

        Assert.IsFalse(TlsFailureMessages.IsSchannelCertificateExpired(SslPolicyErrors.RemoteCertificateChainErrors, null));
    }

    [TestMethod]
    public void SchannelCaCertificateFileUnusable_IsTheMeasuredLine()
    {
        Diagnostics.Arrange("file", "dir.pem");

        var message = TlsFailureMessages.SchannelCaCertificateFileUnusable("dir.pem");

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: failed to open CA file 'dir.pem'", message);

        Assert.AreEqual("schannel: failed to open CA file 'dir.pem'", TlsFailureMessages.SchannelCaCertificateFileUnusable("dir.pem"));
    }

    [TestMethod]
    public void SchannelCaCertificateFileNotFormatted_IsTheMeasuredLine()
    {
        Diagnostics.Arrange("file", "roottrunc.pem");

        var message = TlsFailureMessages.SchannelCaCertificateFileNotFormatted("roottrunc.pem");

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "schannel: CA file 'roottrunc.pem' is not correctly formatted", message);
        Assert.AreEqual("schannel: CA file 'roottrunc.pem' is not correctly formatted", message);
    }

    [TestMethod]
    [DataRow(true, "schannel: failed to extract certificate from CA file 'a.pem': An error occurred during encode or decode operation.")]
    [DataRow(false, "schannel: failed to extract certificate from CA file 'a.pem': Cannot find the requested object.")]
    public void SchannelCaCertificateNotExtracted_IsTheMeasuredLine(bool bodyIsEmpty, string expected)
    {
        Diagnostics.Arrange("body is empty", bodyIsEmpty);

        var message = TlsFailureMessages.SchannelCaCertificateNotExtracted("a.pem", bodyIsEmpty);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);
        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    public void OpenSslCaCertificateFileUnusable_IsTheMeasuredLine()
    {
        Diagnostics.Arrange("file", "bad.pem");

        var message = TlsFailureMessages.OpenSslCaCertificateFileUnusable("bad.pem");

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "error adding trust anchors from file: bad.pem", message);

        Assert.AreEqual("error adding trust anchors from file: bad.pem", TlsFailureMessages.OpenSslCaCertificateFileUnusable("bad.pem"));
    }

    // A CN=localhost certificate, with the subjectAltName entries the callback adds, or
    // none, and the chain built for it.
    private static X509Chain BuildLeafChain(Action<SubjectAlternativeNameBuilder>? addAlternativeNames)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (addAlternativeNames is not null)
        {
            var names = new SubjectAlternativeNameBuilder();
            addAlternativeNames(names);
            request.CertificateExtensions.Add(names.Build());
        }

        using var leaf = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var chain = CreateChain();
        chain.Build(leaf);
        return chain;
    }

    private static X509Chain CreateChain()
    {
        var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return chain;
    }

    private static X509Chain CreateTrustingChain(X509Certificate2 root)
    {
        var chain = CreateChain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        return chain;
    }

    private static X509Certificate2 CreateAuthority(DateTimeOffset notBefore, DateTimeOffset notAfter)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test Authority", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.DigitalSignature, critical: true));
        return request.CreateSelfSigned(notBefore, notAfter);
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 authority)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.Create(
            authority,
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow.AddHours(1),
            [1, 2, 3, 4, 5, 6, 7, 8]);
    }

    [TestMethod]
    [DataRow(X509ChainStatusFlags.NotSignatureValid, "schannel: error 0x00000008")]
    [DataRow(X509ChainStatusFlags.InvalidBasicConstraints, "schannel: error 0x00000400")]
    [DataRow(X509ChainStatusFlags.NotValidForUsage, "schannel: error 0x00000010")]
    [DataRow(X509ChainStatusFlags.HasNotPermittedNameConstraint, "schannel: error 0x00004000")]
    [DataRow(X509ChainStatusFlags.Cyclic, "schannel: error 0x00000080")]
    public void SchannelCaCertificateFileChainError_OtherChainStatus_NamesItsCertTrustValue(X509ChainStatusFlags status, string expected) =>
        Assert.AreEqual(expected, TlsFailureMessages.SchannelCaCertificateFileChainError(status));

    [TestMethod]
    public void SchannelCaCertificateFileChainError_UntrustedRootWithNotValidForUsage_IsTheUntrustedRootLine() =>
        Assert.AreEqual(
            "schannel: the certificate or certificate chain is based on an untrusted root",
            TlsFailureMessages.SchannelCaCertificateFileChainError(X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.NotValidForUsage));

    [TestMethod]
    public void SchannelCaCertificateFileChainError_UntrustedRootOnly_IsStillTheUntrustedRootLine() =>
        Assert.AreEqual(
            "schannel: the certificate or certificate chain is based on an untrusted root",
            TlsFailureMessages.SchannelCaCertificateFileChainError(X509ChainStatusFlags.UntrustedRoot));

    private const string SchannelReadAlertText =
        "schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    private sealed class AlertOnReadStream(bool fromServer, Curl.Tls.TlsAlertDescription alert = Curl.Tls.TlsAlertDescription.CertificateUnknown) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => 0;

        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new Curl.Tls.TlsAlertException(alert, fromServer);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }

    [TestMethod]
    public void SchannelHandBuiltAlertReadFailure_WithoutPeerVerification_IsTheSchannelReadPhaseText() =>
        Assert.AreEqual(SchannelReadAlertText, TlsFailureMessages.SchannelHandBuiltAlertReadFailure(peerVerified: false));

    [TestMethod]
    public void SchannelHandBuiltAlertReadFailure_WithPeerVerification_IsRecvFailureConnectionAborted() =>
        Assert.AreEqual("Recv failure: Connection was aborted", TlsFailureMessages.SchannelHandBuiltAlertReadFailure(peerVerified: true));

    [TestMethod]
    public async Task HandBuiltReadAsync_ServerAlertWithMessageSet_FailsWithThatMessage()
    {
        var connection = new HandBuiltTlsConnection(new AlertOnReadStream(fromServer: true, Curl.Tls.TlsAlertDescription.CertificateRequired), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: false)
        {
            AlertReadFailureMessage = SchannelReadAlertText,
        };

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(SchannelReadAlertText, failure.Message);
    }

    [TestMethod]
    public async Task HandBuiltReadAsync_ServerFatalAlertWithNoMessageSet_FailsWithOpenSslSslReadText()
    {
        var connection = new HandBuiltTlsConnection(new AlertOnReadStream(fromServer: true), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: true);

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual("OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000416:SSL routines::ssl/tls alert certificate unknown, errno 0", failure.Message);
    }

    [TestMethod]
    public async Task HandBuiltReadAsync_ClientAlertWithMessageSet_LetsTheAlertEscape()
    {
        var connection = new HandBuiltTlsConnection(new AlertOnReadStream(fromServer: false), new StallingConnection(), null, string.Empty, matchesOpenSslBuild: false)
        {
            AlertReadFailureMessage = SchannelReadAlertText,
        };

        await Assert.ThrowsExactlyAsync<Curl.Tls.TlsAlertException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));
    }

    // curl 8.24.0 (Schannel) against a .NET server that rejects the client's answer after a TLS 1.2 handshake (BL-7389).
    [TestMethod]
    [DataRow(unchecked((int)0x80090327), true, true, "SEC_E_DECRYPT_FAILURE", DisplayName = "TLS 1.2, certificate asked, certificate unknown")]
    [DataRow(unchecked((int)0x80090325), true, true, "SEC_E_DECRYPT_FAILURE", DisplayName = "TLS 1.2, certificate asked, untrusted root")]
    [DataRow(unchecked((int)0x80090327), false, true, "SEC_E_CERT_UNKNOWN", DisplayName = "TLS 1.3 keeps the alert's status")]
    [DataRow(unchecked((int)0x80090327), true, false, "SEC_E_CERT_UNKNOWN", DisplayName = "No certificate asked keeps the alert's status")]
    public void AlertReadFailure_Tls12AfterACertificateRequest_IsDecryptFailure(int status, bool isTls12, bool requested, string expected)
    {
        var failure = new IOException("read", new System.ComponentModel.Win32Exception(status));

        var text = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false, serverRequestedClientCertificate: requested, isTls12: isTls12);

        StringAssert.StartsWith(text, "schannel: failed to read data from server: " + expected);
    }
}
