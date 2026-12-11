using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// EXT-208: the helper handler tells the transfer hooks that it can never be handed an authorization, so an OAuth 2.0 flow
/// refuses the transfer before it fetches a token (ADR-1552).
/// </summary>
[TestClass]
public sealed class FitnessExt208Tests
{
    [TestMethod]
    public void HelperProtocolHandler_IsAnAuthorizationRefusingProtocolHandler() =>
        Assert.IsInstanceOfType<IAuthorizationRefusingProtocolHandler>(
            new HelperProtocolHandler(new Dictionary<string, string>(), new ScriptedHelperProcessStarter(new ScriptedHelperProcess("get\n\nok\n"))));
}
