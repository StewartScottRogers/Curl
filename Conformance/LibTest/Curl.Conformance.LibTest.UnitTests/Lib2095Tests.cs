using System.Text;
using Curl.Api.Codes;
using Curl.Api.Options;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib2095Tests
{
    private static string WriteTemporaryFile(string content)
    {
        string path = Path.Combine(Path.GetTempPath(), "lib2095-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, content);
        return path;
    }

    [TestMethod]
    public void ProgramName_IsTheUpstreamName() => Assert.AreEqual("lib2095", new Lib2095().ProgramName);

    [TestMethod]
    public async Task TestAsync_WhenAnArgumentIsNull_Throws()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 2095, "check");

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2095.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2095.TestAsync(run.Context, null!, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2095.TestAsync(run.Context, run.Steps, null!, CancellationToken.None));
    }

    [TestMethod]
    public void LoadFile_ReadsTheBytes_OrNothingWhenThereIsNoFile()
    {
        string path = WriteTemporaryFile("abc");
        try
        {
            CollectionAssert.AreEqual("abc"u8.ToArray(), Lib2095.LoadFile(path));
            Assert.IsNull(Lib2095.LoadFile(null));
            Assert.IsNull(Lib2095.LoadFile(path + ".missing"));
            Assert.IsNull(Lib2095.LoadFile(Path.GetTempPath()));
            Assert.IsNull(Lib2095.LoadFile(string.Empty));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task Check_WhenBothBlobOptionsAreSupported_WritesNothingAndSucceeds()
    {
        var run = new PortRun(new FakeCurlEngine(), 2095, "check");

        LibTestResult result = await new Lib2095().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.OutputText);
    }

    [TestMethod]
    public void CheckBlobOptions_WhenTheCertificateBlobIsRefused_NamesItAndStops()
    {
        var run = new PortRun(null, 2095, "check");
        var tried = new List<Libcurl.Options.CurlOption>();

        CurlCode result = Lib2095.CheckBlobOptions(run.Context, (option, _) => { tried.Add(option); return CurlCode.NotBuiltIn; });

        Assert.AreEqual(CurlCode.NotBuiltIn, result);
        CollectionAssert.AreEqual(new[] { Libcurl.Options.CurlOption.SslcertBlob }, tried);
        Assert.AreEqual("CURLOPT_SSLCERT_BLOB is not supported\n", run.OutputText);
    }

    [TestMethod]
    public void CheckBlobOptions_WhenTheKeyBlobIsRefused_NamesIt()
    {
        var run = new PortRun(null, 2095, "check");

        CurlCode result = Lib2095.CheckBlobOptions(run.Context, (option, _) => option == Libcurl.Options.CurlOption.SslkeyBlob ? CurlCode.UnknownOption : CurlCode.Ok);

        Assert.AreEqual(CurlCode.UnknownOption, result);
        Assert.AreEqual("CURLOPT_SSLKEY_BLOB is not supported\n", run.OutputText);
    }

    [TestMethod]
    public void CheckBlobOptions_WhenAnArgumentIsNull_Throws()
    {
        var run = new PortRun(null, 2095, "check");

        Assert.ThrowsExactly<ArgumentNullException>(() => Lib2095.CheckBlobOptions(null!, (_, _) => CurlCode.Ok));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib2095.CheckBlobOptions(run.Context, null!));
    }

    [TestMethod]
    public async Task Check_OnACleanedUpLibrary_SucceedsWithoutAHandle()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2095, "check");

        await Lib2095.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(CurlCode.Ok, run.Steps.Result);
        Assert.AreEqual(string.Empty, run.OutputText);
    }

    [TestMethod]
    public async Task Transfer_OnACleanedUpLibrary_WritesTheInitFailureAndEndsFailedInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2095, "https://localhost:1/2095");

        await Lib2095.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(CurlCode.FailedInit, run.Steps.Result);
        Assert.AreEqual("curl_easy_init() failed\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Transfer_GivesTheTransferTheThreeFilesAsBlobsAndWritesTheResponse()
    {
        string ca = WriteTemporaryFile("CA");
        string cert = WriteTemporaryFile("CERT");
        string key = WriteTemporaryFile("KEY");
        try
        {
            EasyOptions? seen = null;
            var engine = new FakeCurlEngine
            {
                Performing = o =>
                {
                    seen = o;
                    _ = o.Callbacks.Write!("MooMoo\n"u8);
                    return CurlCode.Ok;
                },
            };
            var run = new PortRun(engine, 2095, "https://localhost:8991/2095", ca, cert, key);

            LibTestResult result = await new Lib2095().RunAsync(run.Context, CancellationToken.None);

            Assert.AreEqual(0, result.ExitCode);
            Assert.AreEqual("MooMoo\n", run.OutputText);
            Assert.AreEqual(Lib2095.UserAgent, seen!.Http.UserAgent);
            Assert.AreEqual("CA", Encoding.ASCII.GetString(seen.Tls.Origin.CertificateAuthorityBlob!.Value.Span));
            Assert.AreEqual("CERT", Encoding.ASCII.GetString(seen.Tls.Origin.CertificateBlob!.Value.Span));
            Assert.AreEqual("KEY", Encoding.ASCII.GetString(seen.Tls.Origin.KeyBlob!.Value.Span));
        }
        finally
        {
            File.Delete(ca);
            File.Delete(cert);
            File.Delete(key);
        }
    }

    [TestMethod]
    public async Task Transfer_WhenTheCertificateFileCannotBeRead_EndsOutOfMemoryWithoutPerforming()
    {
        int performs = 0;
        var run = new PortRun(new FakeCurlEngine { Performing = _ => { performs++; return CurlCode.Ok; } }, 2095, "https://localhost:8991/2095", "missing-ca", "missing-cert", "missing-key");

        LibTestResult result = await new Lib2095().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.OutOfMemory, result.ExitCode);
        Assert.AreEqual(0, performs);
    }

    [TestMethod]
    public async Task Transfer_WhenTheKeyFileCannotBeRead_PerformsWithoutAKeyAndEndsWithTheTransfersCode()
    {
        string cert = WriteTemporaryFile("CERT");
        try
        {
            EasyOptions? seen = null;
            var run = new PortRun(new FakeCurlEngine { Performing = o => { seen = o; return CurlCode.PeerFailedVerification; } }, 2095, "https://localhost:8991/2095", "missing-ca", cert);

            LibTestResult result = await new Lib2095().RunAsync(run.Context, CancellationToken.None);

            Assert.AreEqual((int)CurlCode.PeerFailedVerification, result.ExitCode);
            Assert.IsNull(seen!.Tls.Origin.CertificateAuthorityBlob);
            Assert.IsNull(seen.Tls.Origin.KeyBlob);
            Assert.IsNotNull(seen.Tls.Origin.CertificateBlob);
        }
        finally
        {
            File.Delete(cert);
        }
    }
}
