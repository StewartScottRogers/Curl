using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Wire;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Fitness finding EXT-314 (BL-7462): the device flow writes the server's user code and verification URIs to the terminal
/// with each control character as <c>\xHH</c>.
/// </summary>
[TestClass]
public sealed class FitnessExt314Tests
{
    [TestMethod]
    public void DescribeInstructions_ServerTextWithControlCharacters_EscapesThem()
    {
        var authorization = new OAuth2DeviceAuthorization("DC", "\u001b[31mRED\u001b]0;title\u0007", "http://x/\u001b[2J\u009b", "http://x/\r\nfake: line", 6, 1);

        var instructions = OAuth2DeviceAuthorizationFlow.DescribeInstructions(authorization);

        Assert.AreEqual(
            "To sign in, open http://x/\\x1B[2J\\x9B and enter the code \\x1B[31mRED\\x1B]0;title\\x07\n"
            + "or open http://x/\\x0D\\x0Afake: line, which carries the code.\n",
            instructions);
    }
}
