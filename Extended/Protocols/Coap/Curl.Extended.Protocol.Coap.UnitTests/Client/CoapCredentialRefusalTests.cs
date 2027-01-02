using System.Net;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>
/// Pins that credentials, which CoAP cannot carry, are refused before anything is opened (EXT-351, ADR-2056), and which request
/// options the handler understands, so that composition refuses every other.
/// </summary>
[TestClass]
public sealed class CoapCredentialRefusalTests
{
    [TestMethod]
    [DataRow("coap")]
    [DataRow("coaps")]
    public async Task ExecuteAsync_WithAUserAndPassword_IsExit4AndOpensNothing(string scheme)
    {
        TransferResult result = await RefusedAsync(new TransferContext { Url = CurlUrl.Parse($"{scheme}://h/x"), Output = Stream.Null, Credentials = new NetworkCredential("user", "secret") });

        StringAssert.StartsWith(result.ErrorMessage, $"{scheme}:// does not support -u/--user");
        Assert.DoesNotContain("secret", result.ErrorMessage!);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithABearerToken_IsExit4AndOpensNothing()
    {
        TransferResult result = await RefusedAsync(new TransferContext { Url = CurlUrl.Parse("coap://h/x"), Output = Stream.Null, Http = new HttpRequestOptions { BearerToken = "secret" } });

        StringAssert.StartsWith(result.ErrorMessage, "coap:// does not support --oauth2-bearer");
        Assert.DoesNotContain("secret", result.ErrorMessage!);
    }

    [TestMethod]
    public void UnderstoodRequestOptions_AreTheDataTheUploadTheMethodAndTheCredentialsItRefusesItself()
    {
        var handler = new CoapProtocolHandler(new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused")), length => new byte[length], null!);

        Assert.AreEqual(RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Method | RequestOptions.Credentials | RequestOptions.BearerToken, handler.UnderstoodRequestOptions);
    }

    private static async Task<TransferResult> RefusedAsync(TransferContext context)
    {
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.IsEmpty(connector.Opened);
        return result;
    }
}
