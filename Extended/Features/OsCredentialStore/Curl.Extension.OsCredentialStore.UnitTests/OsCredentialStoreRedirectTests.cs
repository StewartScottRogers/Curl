using System.Net;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OsCredentialStore.UnitTests;

/// <summary>EXT-133: the stored credential stands in for <c>-u</c>, so a followed hop curl withholds <c>-u</c> from gets none.</summary>
[TestClass]
public sealed class OsCredentialStoreRedirectTests
{
    private static readonly NetworkCredential Stored = new("kuser", "KCPW9");

    [TestMethod]
    public async Task ExecuteAsync_HopToAnotherOriginWithoutLocationTrusted_SendsNoCredentialAndAsksNoStore()
    {
        CountingStore store = new();
        var context = Hop(redirectsFollowed: 1, sendsCredentials: false);

        var sent = await RunAsync(store, context);

        Assert.AreSame(context, sent);
        Assert.IsNull(sent.Credentials);
        Assert.AreEqual(0, store.Lookups);
    }

    [TestMethod]
    public async Task ExecuteAsync_HopToAnotherOriginWithLocationTrusted_SendsTheStoredCredential()
    {
        var sent = await RunAsync(new CountingStore(), Hop(redirectsFollowed: 1, sendsCredentials: true));

        Assert.AreSame(Stored, sent.Credentials);
    }

    [TestMethod]
    public async Task ExecuteAsync_HopToTheSameOrigin_SendsTheStoredCredential()
    {
        var sent = await RunAsync(new CountingStore(), Hop(redirectsFollowed: 2, sendsCredentials: true));

        Assert.AreSame(Stored, sent.Credentials);
    }

    [TestMethod]
    public async Task ExecuteAsync_FirstHop_SendsTheStoredCredentialWhateverSendsCookieStringsSays()
    {
        var sent = await RunAsync(new CountingStore(), Hop(redirectsFollowed: 0, sendsCredentials: false));

        Assert.AreSame(Stored, sent.Credentials);
    }

    [TestMethod]
    public async Task ExecuteAsync_NotAnHttpTransfer_SendsTheStoredCredential()
    {
        TransferContext context = new() { Url = CurlUrl.Parse("ftp://files.example.com/x"), Output = new MemoryStream() };

        var sent = await RunAsync(new CountingStore(), context);

        Assert.AreSame(Stored, sent.Credentials);
    }

    private static TransferContext Hop(int redirectsFollowed, bool sendsCredentials) => new()
    {
        Url = CurlUrl.Parse("http://localhost:48002/kcA"),
        Output = new MemoryStream(),
        Http = new HttpRequestOptions { RedirectsFollowed = redirectsFollowed, SendsCookieStrings = sendsCredentials },
    };

    private static async Task<ITransferContext> RunAsync(ICredentialStore store, ITransferContext context)
    {
        ITransferContext? sent = null;
        await new OsCredentialStoreTransferHook(store, "r8-curlreview-test").ExecuteAsync(context, given =>
        {
            sent = given;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return sent!;
    }

    private sealed class CountingStore : ICredentialStore
    {
        public int Lookups { get; private set; }

        public string Name => "counting store";

        public ValueTask<NetworkCredential?> FindAsync(string name, CancellationToken cancellationToken)
        {
            Lookups++;
            return ValueTask.FromResult<NetworkCredential?>(Stored);
        }
    }
}
