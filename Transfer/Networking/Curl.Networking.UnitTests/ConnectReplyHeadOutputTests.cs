using System.Collections;
using System.Text;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// Pins that writing a CONNECT reply's status line early costs a fixed amount for each byte of the head, however long the
/// head and its first line are, with a header output and without one (BL-7623).
/// </summary>
[TestClass]
public sealed class ConnectReplyHeadOutputTests
{
    [TestMethod]
    [DataRow("HTTP/1.1 200 ", true, DisplayName = "a long status line and an output")]
    [DataRow("HTTP/1.1 200 ", false, DisplayName = "a long status line and no output")]
    [DataRow("HTTP/1.1 200 OK\r\n ", true, DisplayName = "a folded status line and an output")]
    [DataRow("junk ", true, DisplayName = "a long line that is no status line and an output")]
    public async Task WriteStatusLineAsync_OverALongHead_ReadsAFixedNumberOfBytesForEachByte(string start, bool hasOutput)
    {
        var head = Encoding.Latin1.GetBytes(start + new string('a', 20000) + "\r\nA: 1\r\n" + new string('b', 20000) + "\r\n\r\n");
        var header = new CountingByteList();
        var output = new ConnectReplyHeadOutput(hasOutput ? new HeadRecordingTransferEvents() : null);
        var endedBytes = 0;

        foreach (var one in head)
        {
            header.Bytes.Add(one);
            endedBytes = one == '\n' ? header.Bytes.Count : endedBytes;
            Assert.IsNull(await output.WriteStatusLineAsync(header, endedBytes));
        }

        Assert.IsLessThanOrEqualTo(head.Length, header.Reads);
    }

    private sealed class CountingByteList : IReadOnlyList<byte>
    {
        public List<byte> Bytes { get; } = [];

        public int Reads { get; private set; }

        public int Count => Bytes.Count;

        public byte this[int index]
        {
            get
            {
                Reads++;
                return Bytes[index];
            }
        }

        public IEnumerator<byte> GetEnumerator()
        {
            for (var index = 0; index < Count; index++)
            {
                yield return this[index];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
