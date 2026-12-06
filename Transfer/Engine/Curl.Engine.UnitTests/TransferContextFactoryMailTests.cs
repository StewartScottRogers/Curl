using System.Net;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Authentication;
using Curl.Cli;
using Curl.Console;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using EasyProtocolOptions = Curl.Api.Options.Protocols.EasyProtocolOptions;

namespace Curl.Engine;

/// <summary>
/// Pins how <see cref="TransferContextFactory" /> carries the mail options into
/// <see cref="TransferContext.Mail" /> (<see cref="MailRequestOptionsMapping" />), and that
/// <see cref="EngineComposition.CreateSaslAuthenticator" /> composes the authenticator from
/// <c>Curl.Authentication.UnitLibrary</c>.
/// </summary>
[TestClass]
public sealed class TransferContextFactoryMailTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("-F", "=hi", true)]
    [DataRow("-X", "NOOP", false)]
    public void Create_SmtpTransfer_MarksTheUploadAsAFormOnlyForFormParts(string option, string value, bool isForm)
    {
        MailRequestOptions mail = MailOf("smtp://example.com/", "--mail-from", "a@b", "--mail-rcpt", "c@d", option, value);

        Diagnostics.Assert("upload is a form", isForm, mail.UploadIsForm);
        Assert.AreEqual(isForm, mail.UploadIsForm);
    }

    [TestMethod]
    public void Create_MailScheme_CarriesEveryMailOptionUnchanged()
    {
        MailRequestOptions mail = MailOf(
            "smtp://example.com/",
            "--mail-from", "from@example.com",
            "--mail-rcpt", "b@example.com",
            "--mail-rcpt", "a@example.com",
            "--mail-rcpt", "",
            "--mail-auth", "auth@example.com",
            "--mail-rcpt-allowfails",
            "-X", "VRFY",
            "--login-options", "AUTH=PLAIN",
            "--sasl-authzid", "zid",
            "--sasl-ir",
            "--oauth2-bearer", "tok");

        Diagnostics.Assert("from / recipients / auth", "from@example.com / b@example.com, a@example.com,  / auth@example.com", $"{mail.From} / {string.Join(", ", mail.Recipients)} / {mail.Auth}");
        Diagnostics.Assert("custom command / login options / authzid / bearer / service name", "VRFY / AUTH=PLAIN / zid / tok / null", $"{mail.CustomCommand} / {mail.LoginOptions} / {mail.SaslAuthorizationIdentity} / {mail.BearerToken} / {mail.ServiceName ?? "null"}");
        Assert.AreEqual("from@example.com", mail.From);
        CollectionAssert.AreEqual(new[] { "b@example.com", "a@example.com", string.Empty }, mail.Recipients.ToArray());
        Assert.AreEqual("auth@example.com", mail.Auth);
        Assert.IsTrue(mail.RecipientAllowFails);
        Assert.AreEqual("VRFY", mail.CustomCommand);
        Assert.AreEqual("AUTH=PLAIN", mail.LoginOptions);
        Assert.AreEqual("zid", mail.SaslAuthorizationIdentity);
        Assert.IsTrue(mail.SaslInitialResponse);
        Assert.AreEqual("tok", mail.BearerToken);
        Assert.IsNull(mail.ServiceName);
    }

    [TestMethod]
    public void Create_ServiceName_CarriesItForSasl()
    {
        string? serviceName = MailOf("smtp://example.com/", "--service-name", "svc").ServiceName;

        Diagnostics.Assert("service name", "svc", serviceName);
        Assert.AreEqual("svc", serviceName);
    }

    [TestMethod]
    public void Create_MailSchemeWithoutMailOptions_CarriesTheDefaults()
    {
        MailRequestOptions mail = MailOf("imap://example.com/");

        Diagnostics.Assert("recipients / upload flags", " / seen", $"{string.Join(", ", mail.Recipients)} / {string.Join(", ", mail.UploadFlags)}");
        Assert.AreEqual(new MailRequestOptions { UploadFlags = mail.UploadFlags, Recipients = mail.Recipients }, mail);
        Assert.IsEmpty(mail.Recipients);
        CollectionAssert.AreEqual(new[] { "seen" }, mail.UploadFlags.ToArray());
    }

    [TestMethod]
    [DataRow("seen,draft,answered", new[] { "answered", "draft", "seen" })]
    [DataRow("flagged,deleted", new[] { "deleted", "flagged", "seen" })]
    [DataRow("-seen", new string[0])]
    public void Create_UploadFlags_AreTheSetFlagsNamesInCurlsOrder(string value, string[] expected)
    {
        MailRequestOptions mail = MailOf("imap://example.com/INBOX", "--upload-flags", value);

        Diagnostics.Assert("upload flags", string.Join(", ", expected), string.Join(", ", mail.UploadFlags));
        CollectionAssert.AreEqual(expected, mail.UploadFlags.ToArray());
    }

    [TestMethod]
    [DataRow("smtp://example.com/")]
    [DataRow("smtps://example.com/")]
    [DataRow("pop3://example.com/")]
    [DataRow("pop3s://example.com/")]
    [DataRow("imap://example.com/")]
    [DataRow("imaps://example.com/")]
    public void Create_EachMailScheme_CarriesMailOptions(string url)
    {
        string? from = MailOf(url, "--mail-from", "from@example.com").From;

        Diagnostics.Assert("from", "from@example.com", from);
        Assert.AreEqual("from@example.com", from);
    }

    [TestMethod]
    [DataRow("ftp://example.com/")]
    [DataRow("file:///x.txt")]
    public void Create_OtherScheme_CarriesNoMailOptions(string url)
    {
        using MemoryStream standardInput = new();
        using MemoryStream output = new();
        Diagnostics.Arrange("command line", url + " --mail-from from@example.com");

        TransferContext context = new TransferContextFactory(standardInput)
            .Create(EasyOptionsFromCommandLine.TransferSettingsOf(Parse(url, "--mail-from", "from@example.com")), HttpOf(url, "--mail-from", "from@example.com"), BehaviourOf(url, "--mail-from", "from@example.com"), TransferOf(url, "--mail-from", "from@example.com"), ProtocolOf(url, "--mail-from", "from@example.com"), ProxyOf(url, "--mail-from", "from@example.com"), AuthenticationOf(url, "--mail-from", "from@example.com"), new EasyNetworkOptions(), CurlUrl.Parse(url), output, null, null, null);
        Diagnostics.Act("mail options", context.Mail?.ToString() ?? "null");

        Diagnostics.Assert("mail options", "null", context.Mail?.ToString() ?? "null");
        Assert.IsNull(context.Mail);
    }

    [TestMethod]
    public async Task CreateSaslAuthenticator_IsTheAuthenticationLibrarysInThePlatformsEncoding()
    {
        ISaslAuthenticator authenticator = EngineComposition.CreateSaslAuthenticator(new SystemSecurityContextFactory());
        SaslRequest request = new(new NetworkCredential("\u00e9", "p"), null, null, null, "smtp", "example.com");
        Diagnostics.Arrange("mechanism / user / password", "PLAIN / U+00E9 / p");

        ISaslExchange exchange = authenticator.Begin("PLAIN", request);
        byte[]? initialResponse = await exchange.GetInitialResponseAsync(CancellationToken.None);
        Diagnostics.Act("authenticator", authenticator.GetType().Name);

        // The bytes differ by platform encoding, so only whether they match is written.
        Diagnostics.Assert("authenticator", nameof(SaslAuthenticator), authenticator.GetType().Name);
        Diagnostics.Assert(
            "initial response is NUL user NUL password in the platform's encoding",
            true,
            CredentialEncoding.CommandLineText.GetBytes("\0\u00e9\0p").AsSpan().SequenceEqual(initialResponse));
        Assert.IsInstanceOfType<SaslAuthenticator>(authenticator);
        CollectionAssert.AreEqual(
            CredentialEncoding.CommandLineText.GetBytes("\0\u00e9\0p"),
            initialResponse);
    }

    /// <summary>Creates the context for <paramref name="url" /> and returns its mail options.</summary>
    private MailRequestOptions MailOf(string url, params string[] arguments)
    {
        Diagnostics.Arrange("command line", string.Join(' ', [url, .. arguments]));
        using MemoryStream standardInput = new();
        using MemoryStream output = new();

        TransferContext context = new TransferContextFactory(standardInput)
            .Create(EasyOptionsFromCommandLine.TransferSettingsOf(Parse([url, .. arguments])), HttpOf([url, .. arguments]), BehaviourOf([url, .. arguments]), TransferOf([url, .. arguments]), ProtocolOf([url, .. arguments]), ProxyOf([url, .. arguments]), AuthenticationOf([url, .. arguments]), new EasyNetworkOptions(), CurlUrl.Parse(url), output, null, null, null);

        Diagnostics.Act("mail options", context.Mail?.ToString() ?? "null");
        Assert.IsNotNull(context.Mail);
        return context.Mail;
    }

    /// <summary>
    /// Parses <paramref name="arguments" /> as if every path exists and returns the accepted options.
    /// </summary>
    private static CommandLineOptions Parse(params string[] arguments)
    {
        CommandLineParseResult parsed = CommandLineParser.Parse(arguments, _ => true);
        Assert.IsTrue(parsed.IsAccepted);
        return parsed.Options;
    }

    private static EasyHttpOptions HttpOf(params string[] arguments) =>
        EasyOptionsFromCommandLine.HttpOf(CommandLineParser.Parse(arguments, _ => true).Options!);

    private static EasyBehaviourOptions BehaviourOf(params string[] arguments) =>
        EasyOptionsFromCommandLine.BehaviourOf(CommandLineParser.Parse(arguments, _ => true).Options!);

    private static EasyTransferOptions TransferOf(params string[] arguments) =>
        EasyOptionsFromCommandLine.TransferOf(CommandLineParser.Parse(arguments, _ => true).Options!);

    private static EasyProtocolOptions ProtocolOf(params string[] arguments) =>
        EasyOptionsFromCommandLine.ProtocolOf(CommandLineParser.Parse(arguments, _ => true).Options!);

    private static EasyAuthenticationOptions AuthenticationOf(params string[] arguments) =>
        EasyOptionsFromCommandLine.AuthenticationOf(CommandLineParser.Parse(arguments, _ => true).Options!);

    private static EasyProxyOptions ProxyOf(params string[] arguments) =>
        EasyOptionsFromCommandLine.ProxyOf(CommandLineParser.Parse(arguments, _ => true).Options!);
}
