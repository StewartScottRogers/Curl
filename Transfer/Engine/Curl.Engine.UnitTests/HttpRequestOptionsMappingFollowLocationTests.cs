using Curl.Api.Options.Authentication;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Cli;
using Curl.Console;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine;

/// <summary>
/// Tests that <see cref="HttpRequestOptionsMapping.Of" /> leaves <see cref="EasyHttpOptions.FollowLocation" /> out under
/// <see cref="EngineTransferSettings.IgnoresFollowLocation" />, as the curl tool's <c>ftp</c> transfer has it (ADR-1500).
/// </summary>
[TestClass]
public sealed class HttpRequestOptionsMappingFollowLocationTests
{
    private static readonly CommandLineOptions NoOptions = CommandLineParser.Parse(["http://example.com/"], _ => true).Options!;

    [TestMethod]
    [DataRow(FollowLocation.None, false, false)]
    [DataRow(FollowLocation.All, false, true)]
    [DataRow(FollowLocation.ObeyCode, false, true)]
    [DataRow(FollowLocation.All, true, false)]
    [DataRow(FollowLocation.ObeyCode, true, false)]
    public void Of_FollowLocation_FollowsRedirectsUnlessIgnored(FollowLocation followLocation, bool ignores, bool expected)
    {
        EngineTransferSettings settings = EasyOptionsFromCommandLine.TransferSettingsOf(NoOptions) with { IgnoresFollowLocation = ignores };

        HttpRequestOptions mapped = HttpRequestOptionsMapping.Of(settings, new EasyHttpOptions { FollowLocation = followLocation }, new EasyBehaviourOptions(), new EasyTransferOptions(), new EasyAuthenticationOptions());

        Assert.AreEqual(expected, mapped.FollowRedirects);
    }
}
