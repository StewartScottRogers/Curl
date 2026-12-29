using System.Text;

namespace Curl.Core.Multipart;

/// <summary>
/// The pieces of a multipart body as it is built: literal text, coalesced into memory
/// segments, and the file streams between them, with the running byte count.
/// </summary>
/// <param name="textEncoding">How literal text becomes bytes.</param>
internal sealed class MultipartBodySegments(Encoding textEncoding) : IDisposable
{
    private readonly List<Stream> segments = [];

    private readonly List<int> callbackSegments = [];

    private readonly List<int> fileSegments = [];

    private readonly Dictionary<int, long> callbackLengths = [];

    private readonly StringBuilder pendingText = new();

    private long knownLength;

    private bool lengthIsKnown = true;

    /// <summary>
    /// Gets the body's size in bytes, or <see langword="null" /> when a segment's size is
    /// unknown. Complete only after <see cref="ToStream" />.
    /// </summary>
    internal long? Length => lengthIsKnown ? knownLength : null;

    /// <summary>
    /// Gets a value indicating whether every segment is read from memory or a file: none is standard input, a pipe
    /// or a callback, which may keep a read waiting.
    /// </summary>
    internal bool IsAtHand { get; private set; } = true;

    internal void MarkNotAtHand() => IsAtHand = false;

    /// <summary>
    /// Gets a value indicating whether a part's data was refused by its encoder, which fails the
    /// body once every file has been opened, as curl fails it only when it reaches that data.
    /// </summary>
    internal bool HoldsRefusedData { get; private set; }

    /// <summary>Records that a part's encoder refused its data.</summary>
    internal void AddRefusedData() => HoldsRefusedData = true;

    /// <summary>Gets the offset in the body where the first standard-input part's data starts, if there is one.</summary>
    internal long? StandardInputDataOffset { get; private set; }

    /// <summary>
    /// Gets or sets how much an earlier part read from standard input, when that is a file: what every later part that
    /// reads it declares, though it has nothing left. 0 when no part has read a file yet.
    /// </summary>
    internal long StandardInputFileSize { get; set; }

    /// <summary>Records that a standard-input part's data starts after what has been appended so far.</summary>
    internal void MarkStandardInputData()
    {
        FlushText();
        StandardInputDataOffset ??= knownLength;
    }

    /// <summary>Appends <paramref name="text" />, sent in the text encoding.</summary>
    /// <param name="text">The text.</param>
    internal void AddText(string text) => pendingText.Append(text);

    /// <summary>Appends <paramref name="content" />, which these segments now own.</summary>
    /// <param name="content">The stream to send.</param>
    /// <param name="length">Its size in bytes, or <see langword="null" /> when unknown.</param>
    internal void AddStream(Stream content, long? length)
    {
        FlushText();
        segments.Add(content);
        knownLength += length ?? 0;
        lengthIsKnown &= length.HasValue;
    }

    /// <summary>
    /// Appends <paramref name="content" />, a <c>curl_mime_data_cb</c> part's read callback, which these
    /// segments now own; the body reads it at most once per read, and passes it once it has given its known size, as
    /// <see cref="ConcatenatedReadStream" /> says. An encoded one reads its callback once per read too.
    /// </summary>
    /// <param name="content">The stream to send.</param>
    /// <param name="length">Its size in bytes, or <see langword="null" /> when unknown.</param>
    internal void AddCallbackStream(Stream content, long? length)
    {
        if (content is EncodedReadStream encoded)
        {
            encoded.ReadsSourceOncePerRead = true;
        }

        MarkNotAtHand();
        AddStream(content, length);
        callbackSegments.Add(segments.Count - 1);
        if (length is { } known)
        {
            callbackLengths[segments.Count - 1] = known;
        }
    }

    /// <summary>
    /// Appends <paramref name="content" />, a file part's opened file, which these segments now own; in a body
    /// that also holds a read callback, the body reads it at most once per read, as <see cref="ConcatenatedReadStream" /> says.
    /// </summary>
    /// <param name="content">The stream to send.</param>
    /// <param name="length">Its size in bytes, or <see langword="null" /> when unknown.</param>
    internal void AddFileStream(Stream content, long? length)
    {
        AddStream(content, length);
        fileSegments.Add(segments.Count - 1);
    }

    /// <summary>Hands every segment to one stream, which then owns them.</summary>
    /// <param name="allowsSeeking">Whether the body seeks when every segment seeks.</param>
    /// <returns>The body, read segment by segment.</returns>
    internal ConcatenatedReadStream ToStream(bool allowsSeeking = true)
    {
        FlushText();
        ConcatenatedReadStream body = new([.. segments], allowsSeeking, [.. callbackSegments], [.. fileSegments], new Dictionary<int, long>(callbackLengths));
        segments.Clear();
        callbackSegments.Clear();
        fileSegments.Clear();
        callbackLengths.Clear();
        return body;
    }

    /// <summary>Disposes every segment not yet handed to <see cref="ToStream" />.</summary>
    public void Dispose()
    {
        foreach (Stream segment in segments)
        {
            segment.Dispose();
        }

        segments.Clear();
    }

    private void FlushText()
    {
        byte[] bytes = EncodeKeepingEscapedBytes(pendingText.ToString());
        pendingText.Clear();
        segments.Add(new MemoryStream(bytes, writable: false));
        knownLength += bytes.Length;
    }

    // Text as bytes in textEncoding, with each lone surrogate from U+DC80 to U+DCFF (a header-file
    // byte UTF-8 could not read, CGR-020) given as that byte; same rule as the HTTP head.
    private byte[] EncodeKeepingEscapedBytes(string text)
    {
        List<byte> bytes = [];
        int runStart = 0;
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] is >= '\uDC80' and <= '\uDCFF' && !char.IsHighSurrogate(text[Math.Max(index - 1, 0)]))
            {
                bytes.AddRange(textEncoding.GetBytes(text[runStart..index]));
                bytes.Add((byte)(text[index] - 0xDC00));
                runStart = index + 1;
            }
        }

        bytes.AddRange(textEncoding.GetBytes(text[runStart..]));
        return [.. bytes];
    }
}
