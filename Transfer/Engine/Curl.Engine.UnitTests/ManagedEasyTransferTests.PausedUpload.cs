using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;

namespace Curl.Engine;

// A CURLOPT_UPLOAD whose read callback pauses before its first byte, answered early with a 401: the request head has
// gone out, so the answer is seen while the callback is paused, with CURLOPT_INFILESIZE and without (BL-7611).
public sealed partial class ManagedEasyTransferTests
{
    [TestMethod]
    [DataRow(3L, DisplayName = "CURLOPT_INFILESIZE set")]
    [DataRow(-1L, DisplayName = "length unknown")]
    public async Task PerformAsync_UploadPausedBeforeItsFirstByte_SendsTheHeadAndSeesTheEarlyAnswer(long inFileSize)
    {
        ScriptedConnector connector = new([Encoding.ASCII.GetBytes(EarlyUnauthorizedResponse)]);
        await using ManagedEasyTransfer easy = (ManagedEasyTransfer)CreateEngine(connector).CreateEasy();
        bool answered = false;
        bool paused = false;
        MemoryStream received = new();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "http://h/p" },
            Transfer = new EasyTransferOptions { Upload = true, InFileSize = inFileSize },
            Callbacks = new EasyCallbackOptions
            {
                Read = _ =>
                {
                    paused = !answered;
                    return answered ? 0 : ReadCallbackResult.Pause;
                },
                Write = data =>
                {
                    answered = true;
                    received.Write(data);
                    if (paused)
                    {
                        paused = false;
                        _ = easy.Pause(CurlPause.Continue);
                    }

                    return data.Length;
                },
            },
        };

        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        CurlCode code = await easy.PerformAsync(timeout.Token);

        Assert.AreEqual(CurlCode.Ok, code);
        Assert.AreEqual("Access denied!\n", Encoding.ASCII.GetString(received.ToArray()));
        StringAssert.StartsWith(Encoding.ASCII.GetString(connector.Written), "PUT /p HTTP/1.1\r\n");
    }
}
