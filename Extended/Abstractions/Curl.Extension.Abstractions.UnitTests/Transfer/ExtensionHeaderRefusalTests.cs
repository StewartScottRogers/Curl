namespace Curl.Extension.Abstractions.Transfer;

/// <summary>BL-7512: a CR, LF or NUL an extension puts in a header fails the transfer and nothing is sent.</summary>
[TestClass]
public sealed class ExtensionHeaderRefusalTests
{
    [TestMethod]
    [DataRow("X-A: 1\rHost: evil")]
    [DataRow("X-A: 1\n\nDELETE / HTTP/1.1")]
    [DataRow("X-A: 1\0")]
    public async Task ExecuteAsync_HookAddsABreakingHeader_FailsAndSendsNothing(string header)
    {
        foreach (var add in new Func<ITransferContext, ITransferContext>[]
        {
            context => context.WithRequestHeaders([header]),
            context => context.WithBearerToken(header),
            context => new HookedTransferContext(context, context.Output, null, null, context.Http! with { Headers = [header] }),
            context => new HookedTransferContext(context, context.Output, null, null, context.Http! with { AuthProbeHeaders = [header] }),
            context => context.WithRequestSigner((_, _, headers) => [.. headers, header]),
        })
        {
            SendingHandler handler = new();

            TransferResult result = await new TransferHooks([new AddingHook(add)]).Around(handler).ExecuteAsync(Context([]));

            Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
            StringAssert.Contains(result.ErrorMessage, "CR, LF or NUL");
            Assert.AreEqual(0, handler.Sent);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderTheUserGave_IsSentAsCurlSendsIt()
    {
        SendingHandler handler = new();
        AddingHook hook = new(context => context.WithRequestHeaders(["X-B: 2"]).WithRequestSigner((_, _, headers) => [.. headers, "Signature: x"]));

        TransferResult result = await new TransferHooks([hook]).Around(handler).ExecuteAsync(Context(["X-A: 1\r\nX-C: 3"]));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, handler.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoHttpOptions_IsSent()
    {
        SendingHandler handler = new();

        await new TransferHooks([new AddingHook(context => context)]).Around(handler).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ftp://h/f"), Output = new MemoryStream() });
        await new TransferHooks([new AddingHook(context => context.WithBearerToken("tok"))]).Around(handler).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ftp://h/f"), Output = new MemoryStream() });

        Assert.AreEqual(2, handler.Sent);
    }

    private static TransferContext Context(IReadOnlyList<string> headers) => new()
    {
        Url = CurlUrl.Parse("http://example.com/"),
        Output = new MemoryStream(),
        Http = new HttpRequestOptions { Headers = headers },
    };

    private sealed class AddingHook(Func<ITransferContext, ITransferContext> add) : ITransferHook
    {
        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) => next(add(context));
    }

    private sealed class SendingHandler : IProtocolHandler
    {
        public int Sent { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            // As curl's handler: the signer is asked while the request head is built, before a byte is written.
            context.SignedHeadersFor("GET", context.Url, context.Http?.Headers ?? []);
            Sent++;
            return ValueTask.FromResult(TransferResult.Success(0));
        }
    }
}
