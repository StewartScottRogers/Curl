using System.Text;
using Curl.Output;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins that parallel <c>-Z</c> transfers sharing one <c>--trace</c> file write whole lines, with no NUL
/// padding and no exception, as curl's single-threaded trace output does (BL-6250).
/// </summary>
[TestClass]
public sealed class TraceFileParallelWriteTests
{
    private const int Transfers = 16;
    private const int InfoLinesPerTransfer = 300;

    [TestMethod]
    public async Task Write_SixteenTransfersAtOnce_WritesOnlyWholeLinesWithoutNulBytes()
    {
        InMemoryFileSystem files = new();
        using TraceFileOpenedOnFirstWriteStream trace = new(files, "tr.txt", new MemoryStream());
        using Barrier start = new(Transfers);

        Task[] transfers = Enumerable.Range(0, Transfers).Select(id => Task.Factory.StartNew(
            () =>
            {
                TraceTransferEventWriter writer = new(
                    trace,
                    TraceDumpFormat.TextOnly,
                    writesTimestamps: false,
                    TimeProvider.System,
                    TlsBackend.OpenSsl);
                start.SignalAndWait();
                for (int line = 0; line < InfoLinesPerTransfer; line++)
                {
                    writer.ReportInfo($"transfer {id} line {line}");
                    writer.ReportResponseHeader("HTTP/2 200\r\n"u8);
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default)).ToArray();
        await Task.WhenAll(transfers);
        trace.Flush();

        byte[] bytes = files.Written["tr.txt"].ToArray();
        Assert.DoesNotContain((byte)0, bytes);
        string[] lines = Encoding.ASCII.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(Transfers * InfoLinesPerTransfer * 3, lines);
        Assert.IsTrue(lines.All(line => line.Contains("* transfer ") || line.Contains("Recv header") || line.Contains(": HTTP/2 200")));
        for (int id = 0; id < Transfers; id++)
        {
            string[] own = lines.Where(line => line.Contains($"* transfer {id} line ")).ToArray();
            Assert.HasCount(InfoLinesPerTransfer, own);
            for (int line = 0; line < InfoLinesPerTransfer; line++)
            {
                Assert.EndsWith($"* transfer {id} line {line}", own[line]);
            }
        }
    }
}
