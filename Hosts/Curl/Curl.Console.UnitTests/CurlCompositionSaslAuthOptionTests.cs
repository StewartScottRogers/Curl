using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins which SASL mechanisms, and which logins without SASL, the auth options allow on <c>pop3://</c>,
/// <c>smtp://</c> and <c>imap://</c>, end to end through the production composition, by the bytes sent. Measured
/// against curl 8.24.0 on 2026-12-27 with a loopback server offering each list (BL-7465 Notes): anything but Basic
/// alone limits SASL to the options' mechanisms and rules out <c>USER</c>/<c>PASS</c>, <c>APOP</c> and <c>LOGIN</c>.
/// </summary>
[TestClass]
public sealed class CurlCompositionSaslAuthOptionTests
{
    private const string Password = "secretpw";

    private const string PlainResponse = "AHUAc2VjcmV0cHc=";

    private static readonly string[] Schemes = ["pop3", "smtp", "imap"];

    /// <summary>The option sets under which curl still sends the password to a server offering <c>PLAIN LOGIN</c>.</summary>
    private static readonly string[] SendingThePassword =
    [
        "",
        "--basic",
        "--basic --no-basic",
        "--digest --no-digest",
        "--anyauth",
        "--basic --digest",
        "--digest --basic",
        "--basic --negotiate",
        "--negotiate --basic",
        "--basic --anyauth",
        "--anyauth --basic",
        "--digest --anyauth",
        "--anyauth --digest",
        "--negotiate --anyauth",
        "--anyauth --negotiate",
        "--basic --oauth2-bearer tok",
        "--anyauth --oauth2-bearer tok",
        "--login-options AUTH=PLAIN",
        "--digest --login-options AUTH=PLAIN",
        "--negotiate --login-options AUTH=*;AUTH=PLAIN",
    ];

    /// <summary>The option sets under which curl sends no <c>AUTH</c> to such a server and exits 67.</summary>
    private static readonly string[] Refusing =
    [
        "--digest",
        "--negotiate",
        "--digest --negotiate",
        "--negotiate --digest",
        "--oauth2-bearer tok",
        "--digest --oauth2-bearer tok",
        "--negotiate --oauth2-bearer tok",
        "--oauth2-bearer tok --digest",
        "--login-options AUTH=DIGEST-MD5",
        "--digest --login-options AUTH=CRAM-MD5",
        "--login-options AUTH=GSSAPI",
    ];

    private static IEnumerable<object[]> PlainLoginCases() =>
        from scheme in Schemes
        from options in SendingThePassword.Concat(Refusing)
        select new object[] { scheme, options, SendingThePassword.Contains(options) };

    [TestMethod]
    [DynamicData(nameof(PlainLoginCases))]
    public async Task CreateRunner_ServerOffersPlainAndLogin_SendsThePasswordOnlyWhereCurlDoes(string scheme, string options, bool sends)
    {
        (int exitCode, string sent) = await RunAsync(scheme, "PLAIN LOGIN", options);

        if (sends)
        {
            StringAssert.Contains(sent, "PLAIN\r\n" + PlainResponse + "\r\n");
        }
        else
        {
            AssertNothingToAuthenticateWith(scheme, sent);
            Assert.AreEqual((int)CurlExitCode.LoginDenied, exitCode);
        }
    }

    [TestMethod]
    [DataRow("pop3", "", "USER u\r\nPASS secretpw\r\n")]
    [DataRow("pop3", "--basic", "USER u\r\nPASS secretpw\r\n")]
    [DataRow("pop3", "--digest --login-options AUTH=*", "USER u\r\nPASS secretpw\r\n")]
    [DataRow("imap", "", "LOGIN u secretpw\r\n")]
    [DataRow("imap", "--basic", "LOGIN u secretpw\r\n")]
    [DataRow("imap", "--digest --login-options AUTH=*", "LOGIN u secretpw\r\n")]
    [DataRow("pop3", "--digest", null)]
    [DataRow("pop3", "--ntlm", null)]
    [DataRow("pop3", "--negotiate", null)]
    [DataRow("pop3", "--anyauth", null)]
    [DataRow("pop3", "--basic --digest", null)]
    [DataRow("pop3", "--oauth2-bearer tok", null)]
    [DataRow("pop3", "--login-options AUTH=PLAIN", null)]
    [DataRow("imap", "--digest", null)]
    [DataRow("imap", "--ntlm", null)]
    [DataRow("imap", "--negotiate", null)]
    [DataRow("imap", "--anyauth", null)]
    [DataRow("imap", "--basic --digest", null)]
    [DataRow("imap", "--oauth2-bearer tok", null)]
    [DataRow("imap", "--login-options AUTH=PLAIN", null)]
    public async Task CreateRunner_ServerOffersNoSasl_LogsInWithThePasswordOnlyWhereCurlDoes(string scheme, string options, string? login)
    {
        (int exitCode, string sent) = await RunAsync(scheme, null, options);

        if (login is null)
        {
            AssertNothingToAuthenticateWith(scheme, sent);
            Assert.AreEqual((int)CurlExitCode.LoginDenied, exitCode);
        }
        else
        {
            StringAssert.Contains(sent, login);
        }
    }

    [TestMethod]
    [DataRow("", true)]
    [DataRow("--login-options AUTH=+APOP", true)]
    [DataRow("--digest --login-options AUTH=+APOP", true)]
    [DataRow("--digest", false)]
    [DataRow("--anyauth", false)]
    public async Task CreateRunner_Pop3ServerOffersApopAlone_SendsTheDigestOnlyWhereCurlDoes(string options, bool sends)
    {
        (int exitCode, string sent) = await RunAsync("pop3", null, options, "+OK hi <1.2@x>\r\n");

        Assert.AreEqual(sends, sent.Contains("APOP u ", StringComparison.Ordinal), sent);
        Assert.IsFalse(sent.Contains(Password, StringComparison.Ordinal), sent);
        Assert.AreEqual(sends, exitCode != (int)CurlExitCode.LoginDenied);
    }

    [TestMethod]
    [DataRow("--anyauth", "PLAIN CRAM-MD5", "PLAIN")]
    [DataRow("", "PLAIN CRAM-MD5", "CRAM-MD5")]
    [DataRow("--basic --negotiate", "PLAIN DIGEST-MD5", "PLAIN")]
    [DataRow("--basic --digest", "PLAIN DIGEST-MD5", "DIGEST-MD5")]
    [DataRow("--digest", "GSSAPI DIGEST-MD5 CRAM-MD5 PLAIN LOGIN", "DIGEST-MD5")]
    [DataRow("--anyauth", "GSSAPI DIGEST-MD5 CRAM-MD5 PLAIN LOGIN", "DIGEST-MD5")]
    [DataRow("--basic --oauth2-bearer tok", "PLAIN LOGIN XOAUTH2 OAUTHBEARER", "OAUTHBEARER")]
    [DataRow("--digest --oauth2-bearer tok", "PLAIN DIGEST-MD5 XOAUTH2", "DIGEST-MD5")]
    public async Task CreateRunner_ServerOffersSeveralMechanisms_ChoosesAmongThoseTheOptionsAllow(string options, string offered, string chosen)
    {
        (_, string sent) = await RunAsync("pop3", offered, options);

        StringAssert.StartsWith(sent, "CAPA\r\nAUTH " + chosen + "\r\n");
    }

    [TestMethod]
    public async Task CreateRunner_DigestFromAConfigFile_SendsNoPassword()
    {
        string config = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(config, "digest\n");

            (int exitCode, string sent) = await RunAsync("pop3", "PLAIN LOGIN", "-K " + config);

            Assert.AreEqual("CAPA\r\n", sent);
            Assert.AreEqual((int)CurlExitCode.LoginDenied, exitCode);
        }
        finally
        {
            File.Delete(config);
        }
    }

    private static void AssertNothingToAuthenticateWith(string scheme, string sent)
    {
        string opening = scheme switch { "pop3" => "CAPA\r\n", "smtp" => "EHLO ", _ => "A001 CAPABILITY\r\n" };
        StringAssert.StartsWith(sent, opening);
        foreach (string credential in (string[])["AUTH", "USER ", "APOP", "LOGIN ", "PASS ", Password, PlainResponse])
        {
            Assert.IsFalse(sent.Contains(credential, StringComparison.Ordinal), sent);
        }
    }

    private static async Task<(int ExitCode, string Sent)> RunAsync(string scheme, string? mechanisms, string options, string pop3Greeting = "+OK hi\r\n")
    {
        ScriptedConnector connector = new([.. Replies(scheme, mechanisms, pop3Greeting).Select(Encoding.ASCII.GetBytes)]);
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();
        string url = scheme == "imap" ? "imap://127.0.0.1:18110/INBOX/;UID=1" : $"{scheme}://127.0.0.1:18110/1";
        string[] mail = scheme == "smtp" ? ["--mail-rcpt", "c@d"] : [];
        string[] given = options.StartsWith("-K ", StringComparison.Ordinal) ? ["-K", options[3..]] : SplitOptions(options);

        int exitCode = await CurlComposition
            .CreateRunner(standardOutput, standardError, standardInput, connector, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(["-sS", "-u", "u:" + Password, .. given, .. mail, url]);

        return (exitCode, Encoding.ASCII.GetString(connector.Written));
    }

    // Splits at spaces; no value here holds one.
    private static string[] SplitOptions(string options) => options.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string[] Replies(string scheme, string? mechanisms, string pop3Greeting) => scheme switch
    {
        "pop3" =>
        [
            pop3Greeting,
            "+OK\r\n" + (mechanisms is null ? string.Empty : "SASL " + mechanisms + "\r\n") + "USER\r\n.\r\n",
            // USER and PASS or APOP are answered +OK; AUTH PLAIN is asked for its response first.
            mechanisms is null ? "+OK\r\n" : "+ \r\n",
            "+OK\r\n",
            "+OK\r\nhi\r\n.\r\n",
            "+OK\r\n",
        ],
        "smtp" => ["220 hi\r\n", "250-x\r\n250 AUTH " + mechanisms + "\r\n", "334 \r\n", "235 ok\r\n", "250 ok\r\n", "221 bye\r\n"],
        _ =>
        [
            "* OK hi\r\n",
            "* CAPABILITY IMAP4rev1" + string.Concat((mechanisms?.Split(' ') ?? []).Select(name => " AUTH=" + name)) + "\r\nA001 OK\r\n",
            mechanisms is null ? "A002 OK\r\n" : "+ \r\n",
            "A002 OK\r\n",
        ],
    };
}
