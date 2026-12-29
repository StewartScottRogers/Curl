using System.Security.Cryptography;
using System.Text;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins <see cref="SaslDigestMd5" /> to the DIGEST-MD5 responses curl sent to
/// <c>Record-CurlExchange.ps1 -Smtp</c> on 2026-09-28 (ADR-0139, BL-537 Notes): curl 8.21.0
/// (mingw, Schannel, SSPI) on Windows and curl 8.18.0 (OpenSSL) under WSL. Each test feeds
/// back the client nonce curl chose, so the response hash must match curl's.
/// </summary>
[TestClass]
public sealed class SaslDigestMd5Tests
{
    private const string Challenge = "realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",algorithm=md5-sess,charset=utf-8";

    private const string DovecotChallenge = "realm=\"\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",charset=\"utf-8\",algorithm=\"md5-sess\"";

    private const string ChallengeWithoutCharset = "realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",algorithm=md5-sess";

    private static readonly Encoding Windows1252 = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(ChallengeWithoutCharset, "33c9355ee13cd9ce118ac5332dfff45e",
        "username=\"user\",realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",cnonce=\"33c9355ee13cd9ce118ac5332dfff45e\",nc=\"00000001\",digest-uri=\"smtp/172.26.96.1\",response=3bd95e0256eb7fec7923e829f85c9339,qop=auth",
        DisplayName = "No charset")]
    [DataRow("nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",algorithm=md5-sess", "bec776c211ac7e5322fccc444cf441d0",
        "username=\"user\",realm=\"\",nonce=\"OA6MG9tEQGm2hh\",cnonce=\"bec776c211ac7e5322fccc444cf441d0\",nc=\"00000001\",digest-uri=\"smtp/172.26.96.1\",response=8809745c4edc2b44067e53e4eb50f8e7,qop=auth",
        DisplayName = "No realm: sent empty")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth-int,AUTH\",algorithm=md5-sess,charset=utf-8", "c28c7f2930b42faad761e33ad9538bf9",
        "username=\"user\",realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",cnonce=\"c28c7f2930b42faad761e33ad9538bf9\",nc=\"00000001\",digest-uri=\"smtp/172.26.96.1\",response=61378d18101f465e47c567ebb7530023,qop=auth",
        DisplayName = "qop=\"auth-int,AUTH\": auth")]
    public void AnswerAsCurl_MatchesCurlOpenSsl(string challenge, string clientNonce, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);
        diagnostics.Arrange("client nonce", clientNonce);
        diagnostics.Arrange("credentials", "user:pencil");

        byte[]? answer = SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "user", "pencil", "smtp/172.26.96.1", clientNonce);

        diagnostics.Act("answer", Encoding.Latin1.GetString(answer!));
        diagnostics.Diff("answer", expected, Encoding.Latin1.GetString(answer!));
        Assert.AreEqual(expected, Encoding.Latin1.GetString(answer!));
    }

    [TestMethod]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",algorithm=md5-sess", DisplayName = "No qop: *")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\"", DisplayName = "No algorithm: *")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",algorithm=MD5-SESS", DisplayName = "algorithm=MD5-SESS: * (compared exactly)")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth-int\",algorithm=md5-sess", DisplayName = "qop=\"auth-int\": *")]
    [DataRow("realm=\"localhost\",qop=\"auth\",algorithm=md5-sess", DisplayName = "No nonce: *")]
    [DataRow("nonce=\"n\",qop=\"auth\",algorithm=\"md5-sess", DisplayName = "Unterminated quote: *")]
    [DataRow("garbage,nonce=\"n\",qop=\"auth\",algorithm=md5-sess", DisplayName = "Text that is no directive first: *")]
    [DataRow("nonce=\"n\"x,qop=\"auth\",algorithm=md5-sess", DisplayName = "Text after a closing quote: *")]
    [DataRow("nonce=\"n\" ,qop=\"auth\",algorithm=md5-sess", DisplayName = "Blank before a comma: *")]
    [DataRow("NONCE=\"n\",qop=\"auth\",algorithm=md5-sess", DisplayName = "Key in capitals: *")]
    [DataRow("nonce=\"n\",qop=\"auth-int, auth\",algorithm=md5-sess", DisplayName = "Blank in the qop list: *")]
    [DataRow("nonce=\"n\",qop=\"auth-int\",qop=\"auth\",algorithm=md5-sess", DisplayName = "First qop without auth: *")]
    [DataRow("", DisplayName = "Empty challenge: *")]
    public void AnswerAsCurl_ChallengeCurlCancels_AnswersNull(string challenge)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);
        diagnostics.Arrange("credentials", "user:pencil");

        byte[]? answer = SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "user", "pencil", "smtp/h", "c");

        diagnostics.Act("answer", answer is null ? "(null)" : Encoding.Latin1.GetString(answer));
        diagnostics.Assert("answer", null, answer);
        Assert.IsNull(SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "user", "pencil", "smtp/h", "c"));
    }

    [TestMethod]
    public async Task Begin_DigestMd5EmptyChallengeSspi_AnswersNullWithACancelReasonThatTheNextMechanismFollows()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", "(empty)");
        Curl.Protocol.Abstractions.ISaslExchange exchange = new SaslAuthenticator(Encoding.UTF8, () => "c", answerDigestMd5AsSspi: true, securityContexts: new ScriptedSecurityContextFactory())
            .Begin("DIGEST-MD5", new Curl.Protocol.Abstractions.SaslRequest(new System.Net.NetworkCredential("u", "s3cret"), null, null, null, "smtp", "127.0.0.1"));

        byte[]? answer = await exchange.RespondAsync(Array.Empty<byte>(), CancellationToken.None);

        diagnostics.Act("answer", answer is null ? "(null)" : "bytes");
        diagnostics.Act("cancel reason", exchange.CancelReason ?? "(null)");
        Assert.IsNull(answer);
        Assert.AreEqual("DIGEST-MD5 handshake failure (empty challenge message)", exchange.CancelReason);
    }

    // BL-6892 (STD-486): curl's own code cancels with * and writes no -v line, so the handler
    // goes on to the next mechanism rather than failing with exit 67.
    [TestMethod]
    [DataRow("realm=\"r\",nonce=\"n1\",qop=\"auth-int\",algorithm=md5-sess", DisplayName = "qop without auth")]
    [DataRow("realm=\"r\",qop=\"auth-int\",algorithm=md5-sess", DisplayName = "No nonce")]
    [DataRow("realm=\"r\",nonce=\"n1\",qop=\"auth-int\"", DisplayName = "No algorithm")]
    public async Task Begin_DigestMd5ChallengeCurlCannotUseCurlBuild_AnswersNullWithAnEmptyCancelReason(string challenge)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);
        Curl.Protocol.Abstractions.ISaslExchange exchange = new SaslAuthenticator(Encoding.UTF8, () => "c", answerDigestMd5AsSspi: false, securityContexts: null)
            .Begin("DIGEST-MD5", new Curl.Protocol.Abstractions.SaslRequest(new System.Net.NetworkCredential("u", "s3cret"), null, null, null, "smtp", "127.0.0.1"));

        byte[]? answer = await exchange.RespondAsync(Encoding.ASCII.GetBytes(challenge), CancellationToken.None);

        diagnostics.Act("answer", answer is null ? "(null)" : "bytes");
        diagnostics.Act("cancel reason", exchange.CancelReason ?? "(null)");
        Assert.IsNull(answer);
        Assert.AreEqual(string.Empty, exchange.CancelReason);
    }


    [TestMethod]
    public async Task Begin_DigestMd5ReadableChallengeCurlBuild_AnswersWithoutACancelReason()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        Curl.Protocol.Abstractions.ISaslExchange exchange = new SaslAuthenticator(Encoding.UTF8, () => "c", answerDigestMd5AsSspi: false, securityContexts: null)
            .Begin("DIGEST-MD5", new Curl.Protocol.Abstractions.SaslRequest(new System.Net.NetworkCredential("u", "s3cret"), null, null, null, "smtp", "127.0.0.1"));

        byte[]? answer = await exchange.RespondAsync("realm=\"localhost\",nonce=\"n\",qop=\"auth\",algorithm=md5-sess"u8.ToArray(), CancellationToken.None);

        diagnostics.Act("answer", answer is null ? "(null)" : "bytes");
        Assert.IsNotNull(answer);
        Assert.IsNull(exchange.CancelReason);
    }

    [TestMethod]
    [DataRow(127, 127, DisplayName = "Values that fill curl's buffers are sent whole")]
    [DataRow(128, 0, DisplayName = "A realm of 128 characters is sent empty")]
    public void AnswerAsCurl_ValuesAtCurlsBufferSizes(int realmLength, int sentRealmLength)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string nonce = new('n', 63);
        string challenge = $"realm=\"{new string('r', realmLength)}\",nonce=\"{nonce}\",qop=\"auth\",algorithm=md5-sess";
        diagnostics.Arrange("realm length", realmLength);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "u", "p", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        StringAssert.Contains(answer, $",realm=\"{new string('r', sentRealmLength)}\",nonce=\"{nonce}\",");
    }

    [TestMethod]
    [DataRow(64, 4, DisplayName = "A nonce of 64 characters: *")]
    [DataRow(1, 64, DisplayName = "A qop of 64 characters: *")]
    public void AnswerAsCurl_ValueTooLongForCurlsBuffer_AnswersNull(int nonceLength, int qopLength)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        string challenge = $"nonce=\"{new string('n', nonceLength)}\",qop=\"{"auth".PadRight(qopLength, ',')}\",algorithm=md5-sess";
        diagnostics.Arrange("challenge", challenge);

        byte[]? answer = SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "u", "p", "smtp/h", "c");

        diagnostics.Assert("answer", null, answer);
        Assert.IsNull(answer);
    }

    [TestMethod]
    public void AnswerAsCurl_DovecotQuotedAlgorithmAndCharset_MatchesCurlOpenSsl()
    {
        // curl 8.18.0 (OpenSSL), measured with Record-CurlExchange.ps1 on 2026-11-24 (BL-5881).
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", DovecotChallenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(
            Encoding.ASCII.GetBytes(DovecotChallenge), Encoding.UTF8, "alice", "pass", "imap/172.26.96.1", "29f805e7a2beb803a6b4e80b7a5f30ed")!);

        const string expected = "username=\"alice\",realm=\"\",nonce=\"OA6MG9tEQGm2hh\",cnonce=\"29f805e7a2beb803a6b4e80b7a5f30ed\",nc=\"00000001\",digest-uri=\"imap/172.26.96.1\",response=925ab5dc3b1ea7523492765d48141bd4,qop=auth";
        diagnostics.Assert("answer", expected, answer);
        Assert.AreEqual(expected, answer);
    }

    [TestMethod]
    public void AnswerAsCurl_QuoteInNonceOrDigestUri_EscapesThemInTheMessageButHashesThemAsGiven()
    {
        // Upstream case 2967: a service name that closes the quote and injects a directive.
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "realm=\"cu\\\"rl\",nonce=\"n\\\"1\",algorithm=md5-sess,qop=\"auth\"";
        diagnostics.Arrange("challenge", challenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(
            Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "us\"er", "secret", "smtp\",injected=1,x=\"/127.0.0.1", "34333231353332313633323137333231")!);

        const string expected = "username=\"us\\\"er\",realm=\"cu\\\"rl\",nonce=\"n\\\"1\",cnonce=\"34333231353332313633323137333231\",nc=\"00000001\",digest-uri=\"smtp\\\",injected=1,x=\\\"/127.0.0.1\",response=";
        diagnostics.Assert("answer", expected, answer);
        StringAssert.StartsWith(answer, expected);
        Assert.AreEqual(32, answer.Length - expected.Length - ",qop=auth".Length);
    }

    [TestMethod]
    public void AnswerAsSspi_DovecotQuotedAlgorithmAndCharset_MatchesCurlSchannel()
    {
        // curl 8.22.0 (Schannel), measured with Record-CurlExchange.ps1 on 2026-11-24 (BL-5881).
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", DovecotChallenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsSspi(
            Encoding.ASCII.GetBytes(DovecotChallenge), Windows1252, "alice", "pass", "imap/127.0.0.1", "38e2d4dfda54075b4a56de821c36fc19")!);

        const string expected = "username=\"alice\",realm=\"\",nonce=\"OA6MG9tEQGm2hh\",digest-uri=\"imap/127.0.0.1\",cnonce=\"38e2d4dfda54075b4a56de821c36fc19\",nc=00000001,response=803907cd585e2c880ba6c67a80dd9ff2,qop=auth,charset=utf-8";
        diagnostics.Assert("answer", expected, answer);
        Assert.AreEqual(expected, answer);
    }

    [TestMethod]
    [DataRow("algorithm=\"md5-sess\",realm=\"r\",nonce=\"n1\",qop=\"auth\"", "r", "n1", DisplayName = "Quoted algorithm first")]
    [DataRow("realm=\"r\", nonce=n1, qop=auth, algorithm=md5-sess", "r", "n1", DisplayName = "Unquoted values, blanks before keys")]
    [DataRow("xnonce=\"bad\",xrealm=\"bad\",nonce=\"good\",realm=\"r\",qop=auth,algorithm=md5-sess", "r", "good", DisplayName = "A key is matched whole")]
    [DataRow("nonce=\"n1\",realm=\"a\",realm=\"b\",qop=auth,algorithm=md5-sess,algorithm=md5", "a", "n1", DisplayName = "The first of a repeated key")]
    [DataRow("nonce=\"n1\",qop=auth,algorithm=\"md5\\-sess\",garbage", "", "n1", DisplayName = "Escaped algorithm, garbage after the keys")]
    [DataRow("realm =\"r\",nonce=\"n1\",qop=auth,algorithm=md5-sess,", "", "n1", DisplayName = "A blank before = is part of the key")]
    [DataRow("nonce=\"n1\",realm=a\"b ,qop=auth,algorithm=md5-sess", "a\\\"b ", "n1", DisplayName = "An unquoted value keeps quotes and blanks")]
    public void AnswerAsCurl_ReadsDirectivesAsCurlOpenSsl(string challenge, string realm, string nonce)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "u", "p", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        StringAssert.Contains(answer, $",realm=\"{realm}\",nonce=\"{nonce}\",");
    }

    [TestMethod]
    [DataRow("  nonce = \"n1\" , qop= auth ,ALGORITHM =\"MD5-SESS\"   ", "n1", false, DisplayName = "Blanks around keys and values, keys in any case")]
    [DataRow("xnonce=bad,nonce=a\\b,,qop=\"auth-int, auth\",algorithm=md5-sess,xcharset=utf-8", "a\\b", false, DisplayName = "Empty directive, blank in the qop list")]
    [DataRow("nonce=\"a\\\"b\",qop=auth-int,qop=\"\",algorithm=md5-sess,CHARSET=\"UTF-8\"", "a\"b", true, DisplayName = "Escapes, the last qop empty, quoted charset")]
    [DataRow("realm=a\"b,realm=c,foo=,nonce=n1,algorithm=md5-sess,charset=latin1", "n1", false, DisplayName = "Repeated realm, empty value, other charset")]
    public void AnswerAsSspi_ReadsDirectivesAsSspi(string challenge, string nonce, bool echoesCharset)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, "u", "p", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        StringAssert.Contains(answer, $",nonce=\"{nonce}\",");
        Assert.AreEqual(echoesCharset, answer.EndsWith(",charset=utf-8", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("us\"er", "48475ffe0d20494c84d18a388e69c216", "97e8c289a1d50f35a591aeda0c6f95c3", "us\\\"er", "", DisplayName = "Quote in the user name")]
    [DataRow("dom\"ain\\us\"er", "515120df6107105282c3fd8110c3888a", "6f1cfef5c0b5e627901c2158cab11c88", "us\\\"er", "dom\\\"ain", DisplayName = "Quote in the domain and the user name")]
    public void AnswerAsSspi_QuoteInUserOrDomain_HashedAsGivenAndSentEscaped(string userWithDomain, string response, string clientNonce, string sentUser, string sentRealm)
    {
        // curl 8.24.0 (Schannel), measured 2026-12-16 over a scripted SMTP server (BL-6814).
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "realm=\"rlm\",nonce=\"abc\",qop=\"auth\",charset=utf-8,algorithm=md5-sess";
        diagnostics.Arrange("userWithDomain", userWithDomain);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, userWithDomain, "pw", "smtp/127.0.0.1", clientNonce)!);

        string expected = $"username=\"{sentUser}\",realm=\"{sentRealm}\",nonce=\"abc\",digest-uri=\"smtp/127.0.0.1\",cnonce=\"{clientNonce}\",nc=00000001,response={response},qop=auth,charset=utf-8";
        diagnostics.Assert("answer", expected, answer);
        Assert.AreEqual(expected, answer);
    }

    [TestMethod]
    [DataRow("a\\b\\c", "username=\"b\\\\c\",realm=\"a\",", DisplayName = "Backslash left in the user name after the domain")]
    [DataRow("d/x\\\"y", "username=\"\\\"y\",realm=\"d/x\",", DisplayName = "Quote after a backslash")]
    public void AnswerAsSspi_BackslashOrQuoteStaysInUserName_SentEscaped(string userWithDomain, string expectedStart)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "nonce=\"abc\",qop=\"auth\",algorithm=md5-sess";
        diagnostics.Arrange("userWithDomain", userWithDomain);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, userWithDomain, "pw", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        StringAssert.StartsWith(answer, expectedStart);
    }

    [TestMethod]
    [DataRow("x\u007f", DisplayName = "DEL in the user name")]
    [DataRow("d\u007f\\x", DisplayName = "DEL in the domain")]
    public void AnswerAsSspi_DelInUserOrDomain_AnswersNull(string userWithDomain)
    {
        // curl 8.24.0 (Schannel) fails these with exit 94 and sends no answer (BL-6814).
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "nonce=\"abc\",qop=\"auth\",algorithm=md5-sess";
        diagnostics.Arrange("userWithDomain", userWithDomain);

        byte[]? answer = SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, userWithDomain, "pw", "smtp/h", "c");

        diagnostics.Act("answer", answer);
        Assert.IsNull(answer);
    }

    [TestMethod]
    public void AnswerAsCurl_QuoteInUserAndRealm_HashedAsGivenAndSentEscaped()
    {
        // Upstream case 907: user us"er, challenge realm="cu\"rl", CURL_ENTROPY=12345678.
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "realm=\"cu\\\"rl\",nonce=\"5300d17a1d695bd411e4cdf96f9548c23ced6175\",algorithm=md5-sess,qop=\"auth\"";
        diagnostics.Arrange("challenge", challenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "us\"er", "secret", "smtp/127.0.0.1", "34333231353332313633323137333231")!);

        const string expected = "username=\"us\\\"er\",realm=\"cu\\\"rl\",nonce=\"5300d17a1d695bd411e4cdf96f9548c23ced6175\",cnonce=\"34333231353332313633323137333231\",nc=\"00000001\",digest-uri=\"smtp/127.0.0.1\",response=53d3347e1b559d23be78934ae4a78488,qop=auth";
        diagnostics.Act("answer", answer);
        diagnostics.Assert("answer", expected, answer);
        Assert.AreEqual(expected, answer);
    }

    [TestMethod]
    public void AnswerAsCurl_ControlCharacterInUserAndNonce_SentAsPercentAndTwoHexDigits()
    {
        // curl 8.24.0's auth_digest_string_quoted writes a byte below space or 0x7f as %XX.
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "nonce=\"n\\\u0001\",qop=\"auth\",algorithm=md5-sess";
        diagnostics.Arrange("challenge", challenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "us\"e\u007fr\u001f", "p", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        StringAssert.StartsWith(answer, "username=\"us\\\"e%7Fr%1F\",realm=\"\",nonce=\"n%01\",");
    }

    [TestMethod]
    public void AnswerAsCurl_UnterminatedChallengeRealm_SentEmptyAndUserBackslashEscaped()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        const string challenge = "nonce=\"n\",qop=\"auth\",algorithm=md5-sess,realm=\"ab\\";
        diagnostics.Arrange("challenge", challenge);

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(Encoding.ASCII.GetBytes(challenge), Encoding.UTF8, "u\\", "p", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        StringAssert.StartsWith(answer, "username=\"u\\\\\",realm=\"\",");
    }

    [TestMethod]
    public void AnswerAsCurl_ChallengeEndsAtNul()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        byte[] challenge = [.. Encoding.ASCII.GetBytes(ChallengeWithoutCharset), 0, .. Encoding.ASCII.GetBytes(",realm=\"other\"")];
        diagnostics.Arrange("challenge", ChallengeWithoutCharset + "\\0,realm=\"other\"");

        string answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsCurl(challenge, Encoding.UTF8, "u", "p", "smtp/h", "c")!);

        diagnostics.Act("answer", answer);
        diagnostics.Assert("contains realm", true, answer.Contains(",realm=\"localhost\",", StringComparison.Ordinal));
        StringAssert.Contains(answer, ",realm=\"localhost\",");
    }

    [TestMethod]
    [DataRow(Challenge, "user", "81eed5b913007ab96776b8224946a866", "user", "", "1ae34deb057c4c638fc093d4913d8f29", ",charset=utf-8",
        DisplayName = "charset=utf-8: echoed")]
    [DataRow(ChallengeWithoutCharset, "user", "5f058a261c6c55ebd62177b774f89c43", "user", "", "b3618740f08190b08487ec025bb8b213", "",
        DisplayName = "No charset")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",algorithm=md5-sess", "user", "8f6e49c3a8cb500c737efec872098058", "user", "", "90a11222fe5d89e0fca4af2856a40e89", "",
        DisplayName = "No qop: auth")]
    [DataRow("nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",algorithm=md5-sess", "user", "db3cf9d6f2b68025ac0e017824904b80", "user", "", "8e74f08e003f976bb9f6b39b5e606d02", "",
        DisplayName = "No realm")]
    [DataRow(ChallengeWithoutCharset, "dom\\user", "5f615aeb6ee98ad080c2b42ead270b95", "user", "dom", "fcfc5faaab992fe8eb259071613f12df", "",
        DisplayName = "dom\\user: realm dom")]
    [DataRow(ChallengeWithoutCharset, "dom/user", "12da7bd6bd22201dfc3fa69ccc446ce1", "user", "dom", "d8fc17d7cb2a49d6c3206453d2c036c8", "",
        DisplayName = "dom/user: realm dom")]
    [DataRow(ChallengeWithoutCharset, "a/b\\c", "e4327076e61189bfd8230536bc03fbf7", "c", "a/b", "ba72293116ddc2ac418a7c8194b2dfd1", "",
        DisplayName = "a/b\\c: the backslash wins")]
    [DataRow(ChallengeWithoutCharset, "a\\b/c", "37adc6aaa86347068ca9bf0ed9045058", "b/c", "a", "e4059fb3e0f799bd1695fab2346d0fc6", "",
        DisplayName = "a\\b/c: the backslash wins")]
    [DataRow(ChallengeWithoutCharset, "user@dom", "06c5c42296c59737d70133a1824cea64", "user@dom", "", "4584df8aeeae0d2a0d9f1ed16b6bebd5", "",
        DisplayName = "user@dom: not split")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",algorithm=MD5-SESS", "user", "146b738a72ad526e5cbc72c0466eb707", "user", "", "ac1ed2e68b44c968126ad5f2db7f341d", "",
        DisplayName = "algorithm=MD5-SESS")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth-int,AUTH\",algorithm=md5-sess,charset=utf-8", "user", "09f59dfb76c9b74b73c96b1c2fbf6a8e", "user", "", "9d947628680d04e6e81a9cf1594634b0", ",charset=utf-8",
        DisplayName = "qop=\"auth-int,AUTH\": auth")]
    public void AnswerAsSspi_MatchesCurlSchannel(
        string challenge, string userWithDomain, string clientNonce, string user, string realm, string response, string charset)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);
        diagnostics.Arrange("user", userWithDomain);
        diagnostics.Arrange("client nonce", clientNonce);

        byte[]? answer = SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, userWithDomain, "pencil", "smtp/127.0.0.1", clientNonce);

        string expected = $"username=\"{user}\",realm=\"{realm}\",nonce=\"OA6MG9tEQGm2hh\",digest-uri=\"smtp/127.0.0.1\",cnonce=\"{clientNonce}\",nc=00000001,response={response},qop=auth{charset}";
        diagnostics.Act("answer", Encoding.Latin1.GetString(answer!));
        diagnostics.Diff("answer", expected, Encoding.Latin1.GetString(answer!));
        Assert.AreEqual(
            $"username=\"{user}\",realm=\"{realm}\",nonce=\"OA6MG9tEQGm2hh\",digest-uri=\"smtp/127.0.0.1\",cnonce=\"{clientNonce}\",nc=00000001,response={response},qop=auth{charset}",
            Encoding.Latin1.GetString(answer!));
    }

    [TestMethod]
    [DataRow(Challenge, "0957e29eb260bffe33a68a21b3dec2df", new byte[] { 0x75, 0x73, 0xC3, 0xA9, 0x72 }, "0f8668bb3b92e4a0df3c4c54ab8174c2",
        DisplayName = "charset=utf-8: UTF-8")]
    [DataRow(ChallengeWithoutCharset, "5d3e2ddb1a8f9cc2ac3261cc4af87934", new byte[] { 0x75, 0x73, 0xE9, 0x72 }, "3a831ace4875f9afe0983ef7fc908e42",
        DisplayName = "No charset: the credential encoding")]
    public void AnswerAsSspi_NonAsciiUser_EncodedAsCurlSchannel(string challenge, string clientNonce, byte[] userBytes, string response)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);
        diagnostics.Arrange("client nonce", clientNonce);
        diagnostics.Bytes("expected user bytes", userBytes);

        byte[] answer = SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, "usér", "pencil", "smtp/127.0.0.1", clientNonce)!;

        diagnostics.Bytes("answer", answer);
        diagnostics.Act("answer", Encoding.Latin1.GetString(answer));
        diagnostics.Diff("user bytes", userBytes, answer[10..(10 + userBytes.Length)]);
        diagnostics.Assert("response", true, Encoding.Latin1.GetString(answer).Contains($",response={response},", StringComparison.Ordinal));
        CollectionAssert.AreEqual(userBytes, answer[10..(10 + userBytes.Length)]);
        StringAssert.Contains(Encoding.Latin1.GetString(answer), $",response={response},");
    }

    [TestMethod]
    public void AnswerAsSspi_UserOutsideLatin1UnderUtf8_HashesTheUtf8Bytes()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("users", "é and U+20AC");
        // RFC 2831 section 2.1.2.1, not measured: the reference build receives its arguments in
        // the ANSI code page, so it cannot be given a name outside ISO 8859-1.
        byte[] challenge = Encoding.ASCII.GetBytes(Challenge);
        string latin1Answer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsSspi(challenge, Windows1252, "é", "p", "smtp/h", "c")!);
        string outsideAnswer = Encoding.Latin1.GetString(SaslDigestMd5.AnswerAsSspi(challenge, Windows1252, "€", "p", "smtp/h", "c")!);

        string expected = "username=\"â\u0082¬\",realm=\"\",nonce=\"OA6MG9tEQGm2hh\",digest-uri=\"smtp/h\",cnonce=\"c\",nc=00000001,response=" + ExpectedUtf8Response() + ",qop=auth,charset=utf-8";
        diagnostics.Act("latin1 answer", latin1Answer);
        diagnostics.Act("outside answer", outsideAnswer);
        diagnostics.Diff("outside answer", expected, outsideAnswer);
        Assert.AreEqual(
            "username=\"â\u0082¬\",realm=\"\",nonce=\"OA6MG9tEQGm2hh\",digest-uri=\"smtp/h\",cnonce=\"c\",nc=00000001,response=" + ExpectedUtf8Response() + ",qop=auth,charset=utf-8",
            outsideAnswer);
        Assert.AreNotEqual(latin1Answer, outsideAnswer);
    }

    [TestMethod]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\"", DisplayName = "No algorithm: exit 94")]
    [DataRow("realm=\"localhost\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth-int\",algorithm=md5-sess", DisplayName = "qop=\"auth-int\": exit 94")]
    [DataRow("realm=\"localhost\",qop=\"auth\",algorithm=md5-sess", DisplayName = "No nonce: exit 94")]
    [DataRow("nonce=\"\",algorithm=md5-sess", DisplayName = "Empty nonce: exit 94")]
    [DataRow("nonce=n,nonce=n,algorithm=md5-sess", DisplayName = "Repeated nonce: exit 94")]
    [DataRow("nonce=n,algorithm=md5-sess,algorithm=md5-sess", DisplayName = "Repeated algorithm: exit 94")]
    [DataRow("nonce=n,algorithm=md5-sess,charset=utf-8,charset=utf-8", DisplayName = "Repeated charset: exit 94")]
    [DataRow("nonce=n,qop=auth,qop=auth-int,algorithm=md5-sess", DisplayName = "Last qop without auth: exit 94")]
    [DataRow("nonce=n,algorithm=md5-sess,", DisplayName = "Trailing comma: exit 94")]
    [DataRow(",,nonce=n,algorithm=md5-sess", DisplayName = "Leading comma: exit 94")]
    [DataRow("nonce=n,algorithm=md5-sess,garbage", DisplayName = "Text that is no directive: exit 94")]
    [DataRow("nonce=\"n\"x,algorithm=md5-sess", DisplayName = "Text after a closing quote: exit 94")]
    [DataRow("nonce=n,algorithm=\"md5-sess", DisplayName = "Unterminated quote: exit 94")]
    public void AnswerAsSspi_ChallengeSspiRejects_AnswersNull(string challenge)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("challenge", challenge);
        diagnostics.Arrange("credentials", "user:pencil");

        byte[]? answer = SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, "user", "pencil", "smtp/h", "c");

        diagnostics.Act("answer", answer is null ? "(null)" : Encoding.Latin1.GetString(answer));
        diagnostics.Assert("answer", null, answer);
        Assert.IsNull(SaslDigestMd5.AnswerAsSspi(Encoding.ASCII.GetBytes(challenge), Windows1252, "user", "pencil", "smtp/h", "c"));
    }

    // RFC 2831's response for user U+20AC, empty realm, password p, cnonce c, smtp/h, with A1 in UTF-8.
    private static string ExpectedUtf8Response()
    {
        byte[] userRealmPassword = MD5.HashData("€::p"u8.ToArray());
        string ha1 = Convert.ToHexStringLower(MD5.HashData([.. userRealmPassword, .. ":OA6MG9tEQGm2hh:c"u8]));
        string ha2 = Convert.ToHexStringLower(MD5.HashData("AUTHENTICATE:smtp/h"u8));
        return Convert.ToHexStringLower(MD5.HashData(Encoding.ASCII.GetBytes($"{ha1}:OA6MG9tEQGm2hh:00000001:c:auth:{ha2}")));
    }

    // curl 8.24.0 (Windows, SSPI), measured through Record-CurlExchange.ps1 -Smtp on 2026-12-28.
    // A null status is a challenge it answers.
    [TestMethod]
    [DataRow("=1", "SEC_E_INTERNAL_ERROR (0x80090304)", DisplayName = "Empty key")]
    [DataRow("nonce=\"a\",algorithm=md5-sess,=1", "SEC_E_INTERNAL_ERROR (0x80090304)", DisplayName = "Empty key last")]
    [DataRow("=,nonce=\"a\"", "SEC_E_INTERNAL_ERROR (0x80090304)", DisplayName = "Empty key and value, then more")]
    [DataRow("nonce=\"a\",=", "SEC_E_ILLEGAL_MESSAGE (0x80090326)", DisplayName = "Lone = at the end")]
    [DataRow("\0", null, DisplayName = "One NUL")]
    [DataRow(",", null, DisplayName = "Lone comma")]
    [DataRow("=", null, DisplayName = "Lone =")]
    [DataRow("\0\0", "SEC_E_ILLEGAL_MESSAGE (0x80090326)", DisplayName = "Two NULs")]
    [DataRow("nonce=\"a\",,algorithm=md5-sess,qop=\"auth\"", "SEC_E_QOP_NOT_SUPPORTED (0x8009030a)", DisplayName = "Two commas hide the algorithm")]
    [DataRow("algorithm=md5-sess,,nonce=\"a\"", "SEC_E_INVALID_TOKEN (0x80090308)", DisplayName = "Two commas hide the nonce")]
    [DataRow("nonce=\"a\",algorithm=md5-sess,,qop=\"auth-int\"", null, DisplayName = "Two commas hide the qop")]
    [DataRow("nonce=\"a\",algorithm=md5-sess,x,y=1", null, DisplayName = "Element without = before another")]
    [DataRow("nonce=\"a\",algorithm=md5-sess, , qop=\"auth-int\"", "SEC_E_ILLEGAL_MESSAGE (0x80090326)", DisplayName = "Blank inside a key")]
    [DataRow(",a=b", "SEC_E_QOP_NOT_SUPPORTED (0x8009030a)", DisplayName = "Starts with a comma, no algorithm")]
    public void AnswerAsSspi_EmptyKeysAndExtraCommas_AnswersOrRefusesAsCurlSchannel(string challenge, string? status)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(challenge);

        byte[]? answer = SaslDigestMd5.AnswerAsSspi(bytes, Encoding.Latin1, "user", "pass", "smtp/127.0.0.1", "0123456789abcdef");

        Assert.AreEqual(status is null, answer is not null);
        if (status is not null)
        {
            StringAssert.StartsWith(SaslDigestMd5.SspiRefusalStatusOf(bytes, "user"), status);
        }
    }
}
