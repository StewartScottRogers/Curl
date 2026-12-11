using Curl.Extended.Protocol.Coap.Wire;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>
/// EXT-213: the CoAP response code is the transfer's <c>%{response_code}</c> (class times 100 plus detail, as 4.04 is 404),
/// whether the transfer succeeds, is stopped by <c>-f</c> or writes an error body.
/// </summary>
[TestClass]
public sealed class CoapResponseCodeReportTests
{
    [TestMethod]
    public async Task ExecuteAsync_AContentResponse_ReportsResponseCode205()
    {
        TransferResult result = await RunAsync(CoapCode.Content, HttpFailMode.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(205, result.Report!.ResponseCode);
    }

    [TestMethod]
    [DataRow(HttpFailMode.None, 0)]
    [DataRow(HttpFailMode.Fail, 22)]
    [DataRow(HttpFailMode.FailWithBody, 22)]
    public async Task ExecuteAsync_ANotFoundResponse_ReportsResponseCode404WhateverTheExitCode(HttpFailMode fail, int exitCode)
    {
        TransferResult result = await RunAsync(CoapCode.NotFound, fail);

        Assert.AreEqual(exitCode, (int)result.ExitCode);
        Assert.AreEqual(404, result.Report!.ResponseCode);
    }

    private static async Task<TransferResult> RunAsync(CoapCode code, HttpFailMode fail)
    {
        var channel = new ScriptedDatagramChannel((_, sent) => [CoapProtocolHandlerTests.Piggybacked(sent, code, [])]);
        var handler = CoapProtocolHandlerTests.Handler(channel);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("coap://h/"),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions { Fail = fail },
            TimeProvider = new ImmediateTimeProvider(),
        });
    }
}
