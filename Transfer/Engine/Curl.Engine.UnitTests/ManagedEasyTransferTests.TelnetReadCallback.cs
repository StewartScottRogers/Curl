using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

// A telnet transfer reads CURLOPT_READFUNCTION as its upload without CURLOPT_UPLOAD, as curl 8.24.0's telnet_do does (upstream test1695, BL-6847).
public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    public async Task PerformAsync_TelnetPostWithAReadCallback_GivesTheHandlerTheCallbacksBytesAsItsUpload()
    {
        byte[] uploaded = new byte[5];
        RecordingProtocolHandler handler = new("telnet", async context =>
        {
            await context.Upload!.ReadExactlyAsync(uploaded, context.CancellationToken);
            return TransferResult.Success(0);
        });
        await using ManagedEasyTransfer easy = EasyOver(handler);
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "telnet://h/" },
            Http = new EasyHttpOptions { Post = true },
            Callbacks = new EasyCallbackOptions { Read = ReaderOf("hello") },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual("hello", System.Text.Encoding.ASCII.GetString(uploaded));
    }

    [TestMethod]
    public async Task PerformAsync_TelnetPostWhoseReadCallbackAborts_ReturnsAbortedByCallbackWithLibcurlsText()
    {
        RecordingProtocolHandler handler = new("telnet", async context =>
        {
            try
            {
                await context.Upload!.ReadExactlyAsync(new byte[1], context.CancellationToken);
            }
            catch (RequestBodyReadFailedException failure)
            {
                return TransferResult.Failure(failure.ExitCode, failure.Message);
            }

            return TransferResult.Success(0);
        });
        await using ManagedEasyTransfer easy = EasyOver(handler);
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "telnet://h/" },
            Http = new EasyHttpOptions { Post = true },
            Callbacks = new EasyCallbackOptions { Read = _ => ReadCallbackResult.Abort },
        };

        CurlCode code = await easy.PerformAsync(CancellationToken.None);

        Assert.AreEqual(CurlCode.AbortedByCallback, code);
        Assert.AreEqual(CallbackReadStream.AbortedText, easy.ErrorText);
    }

    [TestMethod]
    public async Task PerformAsync_TelnetWithNoReadCallbackAndNoUpload_UploadsNothingOfTheHandles()
    {
        RecordingProtocolHandler handler = RecordingProtocolHandler.WritingPath("telnet");
        await using ManagedEasyTransfer easy = EasyOver(handler);
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "telnet://h/" },
            Transfer = new EasyTransferOptions(),
        };

        await easy.PerformAsync(CancellationToken.None);

        Assert.IsNotInstanceOfType<CallbackReadStream>(handler.Contexts[0].Upload);
    }
}
