using Curl.Core;
using Curl.Engine;

namespace Curl.Console;

/// <summary>
/// Pins STD-546 (BL-7019) in <see cref="CurlCommandRunner" />: <c>-T</c> to an <c>ipfs://</c> or <c>ipns://</c> URL
/// appends the file name before the gateway rewrite, measured on curl 8.23.0 on 2026-12-22.
/// </summary>
[TestClass]
public sealed class IpfsUploadFileNameTests
{
    private readonly InMemoryFileSystem fileSystem = new();

    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    [TestMethod]
    [DataRow("ipfs://QmX/", "http://gw:1/ipfs/QmX/f.txt", "http://gw:1/ipfs/QmX/g.txt")]
    [DataRow("ipfs://QmX", "http://gw:1/ipfs/QmX/f.txt", "http://gw:1/ipfs/QmX/g.txt")]
    [DataRow("ipns://name/", "http://gw:1/ipns/name/f.txt", "http://gw:1/ipns/name/g.txt")]
    [DataRow("ipfs://QmX/sub/", "http://gw:1/ipfs/QmX/sub/f.txt", "http://gw:1/ipfs/QmX/sub/g.txt")]
    [DataRow("ipfs://QmX/dir", "http://gw:1/ipfs/QmX/dir", "http://gw:1/ipfs/QmX/dir")]
    public async Task RunAsync_UploadGlobToAnIpfsUrl_NamesEachFileAsCurlDoes(string url, string first, string second)
    {
        fileSystem.ExistingContent["f.txt"] = [1];
        fileSystem.ExistingContent["g.txt"] = [2];

        int exitCode = await RunAsync(["-sS", "-T", "{f,g}.txt", "--ipfs-gateway", "http://gw:1", url]);

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { first, second }, http.Contexts.Select(context => context.Url.OriginalString).ToArray());
    }

    private Task<int> RunAsync(IReadOnlyList<string> arguments) =>
        new CurlCommandRunner(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            fileSystem,
            fileSystem,
            new MemoryStream(),
            new MemoryStream(),
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: fileSystem,
            readEnvironmentVariable: _ => null).RunAsync(arguments);
}
