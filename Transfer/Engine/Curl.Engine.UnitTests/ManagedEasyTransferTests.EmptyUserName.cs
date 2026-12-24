using Curl.Api.Options;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Network;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="Protocol.Abstractions.ITransferContext.UserNameGivenEmpty" /> (STD-604): set when <c>-u</c> gives an
/// empty user name and no netrc entry supplies the credentials, as curl 8.24.0 refuses an <c>ldap://</c> URL with exit 3.
/// </summary>
public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    [DataRow(":", NetrcUsage.Ignored, null, true, DisplayName = "-u :")]
    [DataRow(":p", NetrcUsage.Ignored, null, true, DisplayName = "-u :p")]
    [DataRow("u:", NetrcUsage.Ignored, null, false, DisplayName = "-u u:")]
    [DataRow(null, NetrcUsage.Ignored, null, false, DisplayName = "no -u")]
    [DataRow(":", NetrcUsage.Required, "machine other login bob password p\n", true, DisplayName = "-u : and no netrc entry")]
    [DataRow(":", NetrcUsage.Required, "machine h login bob password p\n", false, DisplayName = "-u : and a netrc entry")]
    [DataRow(":", NetrcUsage.Required, "machine h password p\n", false, DisplayName = "-u : and a netrc entry with no login")]
    [DataRow(null, NetrcUsage.Required, "machine h password p\n", false, DisplayName = "a netrc entry with no login")]
    public async Task PerformAsync_UserOption_SaysWhetherItGivesAnEmptyUserName(string? userPassword, NetrcUsage netrc, string? netrcText, bool expected)
    {
        RecordingProtocolHandler handler = RecordingProtocolHandler.WritingPath("ldap");
        await using ManagedEasyTransfer easy = EasyReadingNetrc(handler, netrcText);
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "ldap://h/dc=x" },
            Authentication = new EasyAuthenticationOptions { UserPassword = userPassword, Netrc = netrc, NetrcFile = NetrcPath },
        };

        await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(expected, handler.Contexts.Single().UserNameGivenEmpty);
    }
}
