using System.Diagnostics.CodeAnalysis;
using System.Text;
using Curl.Api.Info;
using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// Pins STD-556 (BL-7045): the separator of <c>%header{name:all:separator}</c> has its backslash
/// escapes read as curl 8.24.0 reads them (measured 2026-12-23).
/// </summary>
[TestClass]
public sealed class WriteOutHeaderSeparatorEscapeTests
{
    [TestMethod]
    [DataRow(@"\n", "1\n2")]
    [DataRow(@"\t", "1\t2")]
    [DataRow(@"\r", "1\r2")]
    [DataRow(@"a\nb", "1a\nb2")]
    [DataRow(@"{\n}", "1{\n2}")]
    [DataRow(@"\}", "1}2")]
    [DataRow(@"\q", @"1\q2")]
    [DataRow(@"\x41", @"1\x412")]
    [DataRow(@"\\n", @"1\\n2")]
    [DataRow(@"x\\}y", @"1x\\}y2")]
    [DataRow(@"x\\\}y", @"1x\\}y2")]
    public async Task RenderAsync_HeaderAllSeparator_ReadsItsEscapes(string separator, string expected)
    {
        TransferResult result = TransferResult.Success(0) with { Report = new TransferReport { ResponseHeaders = [new("X-M", "1"), new("X-M", "2")] } };
        WriteOutTemplateRenderer renderer = new(new NoFiles(), writesLineFeedAsCrLf: false, WriteOutTimeDialect.Glibc, TimeProvider.System);
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();

        await renderer.RenderAsync("%header{x-m:all:" + separator + "}", new TransferWriteOutVariables(new TransferInfo(), result, "http://127.0.0.1:1/", 0), standardOutput, standardError);

        Assert.AreEqual(expected, Encoding.UTF8.GetString(standardOutput.ToArray()));
    }

    private sealed class NoFiles : IWriteOutFileOpener
    {
        public bool TryOpen(string path, bool append, [NotNullWhen(true)] out Stream? stream)
        {
            stream = null;
            return false;
        }
    }
}
