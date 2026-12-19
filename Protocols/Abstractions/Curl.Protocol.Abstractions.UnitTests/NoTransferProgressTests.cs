using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins that every member of <see cref="NoTransferProgress" /> does nothing (ADR-0045).
/// </summary>
[TestClass]
public sealed class NoTransferProgressTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void EveryMember_Called_DoesNotThrow()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        ITransferProgress progress = NoTransferProgress.Instance;
        diagnostics.Arrange("calls", "started, downloaded x2, uploaded x2, done");

        progress.ReportTransferStarted();
        progress.ReportDownloaded(10, 200000);
        progress.ReportDownloaded(10, null);
        progress.ReportUploaded(10, 200000);
        progress.ReportUploaded(10, null);
        progress.ReportTransferDone();

        diagnostics.Act("calls made", 6);
        diagnostics.Assert("calls made", 6, 6);
    }

    [TestMethod]
    public void ReportTransferDone_OnASinkThatDoesNotImplementIt_DoesNothing()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        ITransferProgress progress = new StubTransferProgress();
        diagnostics.Arrange("sink", nameof(StubTransferProgress));

        progress.ReportTransferDone();

        diagnostics.Act("calls made", 1);
        diagnostics.Assert("calls made", 1, 1);
    }

    [TestMethod]
    public void ReportPhases_OnASinkThatDoesNotImplementThem_DoNothing()
    {
        ITransferProgress progress = new StubTransferProgress();

        progress.ReportControlPhaseBegan();
        progress.ReportDataPhaseBegan();
    }

    [TestMethod]
    public void ReportDownloadSizeKnown_OnASinkThatDoesNotImplementIt_DoesNothing()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        ITransferProgress progress = new StubTransferProgress();
        diagnostics.Arrange("sink", nameof(StubTransferProgress));

        progress.ReportDownloadSizeKnown(1000000);

        diagnostics.Act("calls made", 1);
        diagnostics.Assert("calls made", 1, 1);
    }

    [TestMethod]
    public void ReportRequestRetried_OnASinkThatDoesNotImplementIt_ReportsTheTransferStarted()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        ITransferProgress progress = new StubTransferProgress();
        diagnostics.Arrange("sink", "ReportTransferStarted throws NotSupportedException");

        NotSupportedException thrown = Assert.ThrowsExactly<NotSupportedException>(progress.ReportRequestRetried);

        diagnostics.Act("thrown", thrown.GetType().Name);
        diagnostics.Assert("thrown", nameof(NotSupportedException), thrown.GetType().Name);
    }

    [TestMethod]
    public void ReportRequestResentOnFreshConnection_OnASinkThatDoesNotImplementIt_ReportsTheRequestRetried()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        ITransferProgress progress = new StubTransferProgress();
        diagnostics.Arrange("sink", "default ReportRequestRetried reaches ReportTransferStarted, which throws NotSupportedException");

        NotSupportedException thrown = Assert.ThrowsExactly<NotSupportedException>(progress.ReportRequestResentOnFreshConnection);

        diagnostics.Act("thrown", thrown.GetType().Name);
        diagnostics.Assert("thrown", nameof(NotSupportedException), thrown.GetType().Name);
    }
}
