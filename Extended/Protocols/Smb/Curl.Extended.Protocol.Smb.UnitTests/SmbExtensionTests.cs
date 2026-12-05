using Curl.Core;
using Curl.Extended.Protocol.Smb.Fakes;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>Checks the extension's description and handler factory and its registration in <c>Curl.Extension.Composition</c>.</summary>
[TestClass]
public sealed class SmbExtensionTests
{
    private static ProtocolHandlerServices ServicesOver(IConnector connector) => new(connector, null!, null!, null!);

    [TestMethod]
    public void Description_NamesTheSmbAndSmbsSchemes()
    {
        CollectionAssert.AreEqual(new[] { "smb", "smbs" }, SmbExtension.Description.Schemes.ToArray());
        Assert.AreEqual("smb", SmbExtension.Description.Name);
    }

    [TestMethod]
    public void CreateHandler_GivesTheSmbHandler() =>
        Assert.IsInstanceOfType<SmbProtocolHandler>(SmbExtension.CreateHandler(ServicesOver(new RecordingConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "x")))));

    [TestMethod]
    public void CreateHandler_WithoutServices_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => SmbExtension.CreateHandler(null!));

    [TestMethod]
    [DataRow("smb")]
    [DataRow("smbs")]
    public async Task Dispatch_ByDefault_ReachesTheSmbHandler(string scheme)
    {
        RecordingConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "x"));
        ProtocolDispatcher dispatcher = new(ExtendedProtocolHandlers.For(_ => null)!(ServicesOver(connector)));

        TransferResult result = await dispatcher.DispatchAsync(new TransferContext { Url = CurlUrl.Parse($"{scheme}://example.com/share/file"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.HasCount(1, connector.Targets);
    }

    [TestMethod]
    [DataRow("smb")]
    [DataRow("smbs")]
    public async Task Dispatch_WithCurlExtensions0_FailsAsCurlFailsAnUnsupportedScheme(string scheme)
    {
        Assert.IsNull(ExtendedProtocolHandlers.For(name => name == "CURL_EXTENSIONS" ? "0" : null));
        ProtocolDispatcher dispatcher = new([]);

        TransferResult result = await dispatcher.DispatchAsync(new TransferContext { Url = CurlUrl.Parse($"{scheme}://example.com/share/file"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
    }
}
