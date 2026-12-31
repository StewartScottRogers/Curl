using System.Buffers;
using System.IO.Compression;
using Curl.Protocol.Abstractions;
using Curl.Zstandard;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Decodes one content coding of a response body as its encoded bytes arrive, with the BCL
/// decompression streams, failing with the exit 61 messages curl 8.21.0 reports (measured,
/// BL-177 Notes).
/// </summary>
/// <remarks>
/// <para>
/// <c>gzip</c> decodes a gzip stream, or a zlib stream, as curl's zlib does when it is told
/// to detect the header; first bytes that are neither are
/// <see cref="HttpTransferMessages.IncorrectHeaderCheck" />, and a gzip or zlib header naming
/// a method other than deflate is <see cref="HttpTransferMessages.UnknownCompressionMethod" />.
/// <c>deflate</c> decodes a zlib stream, or a raw deflate stream when the first two bytes
/// fail the zlib header check, as curl retries it. The first bytes are held until there are
/// enough to tell. A gzip or zlib trailer whose checksum or size does not match has every
/// decoded byte written first and is <see cref="HttpTransferMessages.IncorrectDataCheck" /> or
/// <see cref="HttpTransferMessages.IncorrectLengthCheck" /> (CGR-071, BL-3600). Any other
/// corrupt data is exit 61
/// <see cref="HttpTransferMessages.BadContentEncoding" /> (ADR-0031).
/// </para>
/// <para>
/// A <c>deflate</c> zlib stream hands out nothing until a first piece of the body has been
/// decoded, or <see cref="OutputSize" /> bytes have: corrupt data found before then writes
/// nothing and is read again as raw deflate for its text, which a zlib header makes
/// <see cref="HttpTransferMessages.InvalidStoredBlockLengths" />, as curl does (BL-5889).
/// </para>
/// <para>
/// A body that ends before its coding's stream does has what was decoded written first, and
/// <see cref="Finish" /> then fails it with exit 61 (<see cref="HttpTransferMessages.GzipStreamEndedBeforeCompletion" />
/// and its Deflate, Brotli and Zstd kin), as curl 8.24.0 does; a body with no bytes is no error
/// (upstream test4271, test4272, test4273, BL-6838).
/// </para>
/// <para>
/// A body with bytes after the end of its gzip member, zlib stream or Brotli stream has the
/// stream decoded and then fails with exit 23
/// <see cref="HttpTransferMessages.ReceivedDataWriteFailed" />, as curl does, or with
/// <see cref="HttpTransferMessages.MultiMemberGzipNotSupported" /> when the bytes after a gzip
/// member start a second one in the same read (curl 8.22.0, BL-2169); bytes after a
/// raw deflate stream are dropped (measured, BL-281 Notes). Brotli is decoded with
/// <see cref="BrotliDecoder" />, which says how many bytes its stream used; the end of a gzip
/// member or a zlib stream is found from its <see cref="HttpContentChecksumTrailer" />.
/// </para>
/// <para>
/// <c>zstd</c> is decoded with <see cref="ZstandardDecoder" />, frame after frame; bytes
/// after the last frame are read as the start of another, so <c>junk</c> there is exit 61
/// <see cref="HttpTransferMessages.BadContentEncoding" />, after the frame's content is
/// written (measured, BL-861 Notes).
/// </para>
/// </remarks>
/// <param name="coding">The coding to decode.</param>
internal sealed class HttpContentCodingDecoder(HttpContentCoding coding) : IDisposable
{
    /// <summary>
    /// The most decoded bytes one piece of output holds.
    /// </summary>
    internal const int OutputSize = 16384;

    private const byte GzipFirstByte = 0x1F;

    private const byte GzipSecondByte = 0x8B;

    private const byte DeflateMethod = 8;

    private const int StoredBlockType = 0;

    private const int DynamicBlockType = 2;

    /// <summary>The bits before the dynamic block's code length code lengths: 3 of block header and 14 of counts.</summary>
    private const int DynamicCountsEnd = 17;

    private const int MaximumLengthSymbols = 286;

    private const int MaximumDistanceSymbols = 30;

    private const int ReservedBlockType = 3;

    /// <summary>
    /// A raw stored block's first byte and its LEN and NLEN fields.
    /// </summary>
    private const int StoredBlockHeaderLength = 5;

    /// <summary>
    /// How many encoded bytes at each end of a piece of the body are fed one at a time: a
    /// gzip trailer's length.
    /// </summary>
    private const int SinglyFedLength = 8;

    /// <summary>The exit 61 text of each coding whose body ended before its stream did (curl 8.24.0).</summary>
    private static readonly Dictionary<HttpContentCoding, string> EndedBeforeCompletionMessages = new()
    {
        [HttpContentCoding.Gzip] = HttpTransferMessages.GzipStreamEndedBeforeCompletion,
        [HttpContentCoding.Deflate] = HttpTransferMessages.DeflateStreamEndedBeforeCompletion,
        [HttpContentCoding.Brotli] = HttpTransferMessages.BrotliStreamEndedBeforeCompletion,
        [HttpContentCoding.Zstandard] = HttpTransferMessages.ZstdStreamEndedBeforeCompletion,
    };

    private readonly HttpContentInput input = new();

    private readonly byte[] output = new byte[OutputSize];

    private readonly ZstandardDecoder zstandard = new();

    private byte[] start = [];

    private Stream? decompressor;

    private BrotliDecoder brotli;

    private HttpContentChecksumTrailer? trailer;

    private byte[] carried = [];

    /// <summary>The first <see cref="HeadLength" /> encoded bytes of the body, to name an in-block fault zlib reports.</summary>
    private byte[] head = [];

    private const int HeadLength = 65536;
    private const int PlainGzipHeaderLength = 10;
    private const int ZLibHeaderLength = 2;

    private bool ended;

    /// <summary>Whether any encoded byte has arrived.</summary>
    private bool received;

    /// <summary>Whether the last Zstandard frame to start has not ended.</summary>
    private bool zstandardFrameOpen;

    /// <summary>How many decoded bytes <see cref="output" /> holds that are not yet handed out.</summary>
    private int heldLength;

    /// <summary>Whether any decoded byte has been handed out.</summary>
    private bool handedOut;

    /// <summary>The text of the failed trailer check, thrown once the bytes decoded before it are handed out.</summary>
    private string? failedCheck;

    /// <summary>
    /// How many encoded bytes have been fed to the decompression stream.
    /// </summary>
    private long fedTotal;

    /// <summary>
    /// <see cref="fedTotal" /> when the decompression stream last decoded something, or
    /// <see langword="null" /> before it has.
    /// </summary>
    private long? fedAtLastOutput;

    /// <summary>
    /// Decodes the next piece of the encoded body.
    /// </summary>
    /// <param name="encoded">The next encoded bytes.</param>
    /// <returns>
    /// The decoded bytes, in pieces of at most <see cref="OutputSize" />; each piece is valid
    /// only until the next is asked for.
    /// </returns>
    /// <exception cref="HttpTransferException">
    /// The encoded bytes are corrupt (exit 61), or go on after the end of the stream (exit 23).
    /// </exception>
    internal IEnumerable<ReadOnlyMemory<byte>> Decode(ReadOnlyMemory<byte> encoded)
    {
        if (ended)
        {
            throw BytesAfterTheEnd();
        }

        received = true;
        return coding switch
        {
            HttpContentCoding.Brotli => DecodeBrotli(encoded),
            HttpContentCoding.Zstandard => DecodeZstandard(encoded),
            _ => NamingTheEndedStream(DecodeDeflate(encoded)),
        };
    }

    /// <summary>
    /// Passes <paramref name="pieces" /> on; a failure zlib words also names the coding's stream as ended before
    /// completion in a later <c>-v</c> line, as curl 8.24.0 does (measured, BL-7676).
    /// </summary>
    private IEnumerable<ReadOnlyMemory<byte>> NamingTheEndedStream(IEnumerable<ReadOnlyMemory<byte>> pieces)
    {
        using IEnumerator<ReadOnlyMemory<byte>> reader = pieces.GetEnumerator();
        while (MoveNextNamingTheEndedStream(reader))
        {
            yield return reader.Current;
        }
    }

    private bool MoveNextNamingTheEndedStream(IEnumerator<ReadOnlyMemory<byte>> reader)
    {
        try
        {
            return reader.MoveNext();
        }
        catch (HttpTransferException failure) when (HttpTransferMessages.IsContentUnencodingError(failure.Message))
        {
            failure.LinesAfterBodyFailure = [EndedBeforeCompletionMessages[coding]];
            throw;
        }
    }

    /// <summary>
    /// Ends the body: fails when encoded bytes arrived and the coding's stream did not finish,
    /// as curl 8.24.0's end-of-body flush does for each coding (BL-6838).
    /// </summary>
    /// <exception cref="HttpTransferException">The stream ended before completion (exit 61).</exception>
    internal void Finish()
    {
        if (received && !StreamIsComplete())
        {
            throw Corrupt(EndedBeforeCompletionMessages[coding]);
        }
    }

    /// <summary>
    /// Tells whether the stream of the encoded bytes that arrived has reached its end: a gzip
    /// member's end is found from its trailer, a zlib or raw deflate stream says so itself.
    /// </summary>
    private bool StreamIsComplete()
    {
        return coding switch
        {
            HttpContentCoding.Zstandard => !zstandardFrameOpen,
            HttpContentCoding.Brotli => ended,
            _ => ended || (decompressor is not null and not GZipStream && HasFinished(decompressor)),
        };
    }

    /// <summary>
    /// Releases the decompression stream, if one was chosen, and the Brotli decoder.
    /// </summary>
    public void Dispose()
    {
        decompressor?.Dispose();
        brotli.Dispose();
    }

    private IEnumerable<ReadOnlyMemory<byte>> DecodeBrotli(ReadOnlyMemory<byte> encoded)
    {
        OperationStatus status;
        do
        {
            status = brotli.Decompress(encoded.Span, output, out int consumed, out int written);
            encoded = encoded[consumed..];
            if (written > 0)
            {
                yield return output.AsMemory(0, written);
            }
        }
        while (status == OperationStatus.DestinationTooSmall);

        if (status == OperationStatus.InvalidData)
        {
            // curl 8.24.0's Brotli writer fails with no text of its own; the end-of-transfer
            // flush, finding the decoder used and unfinished, supplies this one (GF-0152).
            throw Corrupt(HttpTransferMessages.BrotliStreamEndedBeforeCompletion);
        }

        ended = status == OperationStatus.Done;
        if (!encoded.IsEmpty)
        {
            throw BytesAfterTheEnd();
        }
    }

    /// <summary>
    /// Decodes Zstandard frames one after another, as libzstd does for curl: bytes after a
    /// frame start the next one, so bytes that are no frame are corrupt (exit 61), never
    /// bytes after the end.
    /// </summary>
    private IEnumerable<ReadOnlyMemory<byte>> DecodeZstandard(ReadOnlyMemory<byte> encoded)
    {
        OperationStatus status;
        do
        {
            status = zstandard.Decompress(encoded.Span, output, out int consumed, out int written);
            encoded = encoded[consumed..];
            if (written > 0)
            {
                yield return output.AsMemory(0, written);
            }
        }
        while (status == OperationStatus.DestinationTooSmall || (status == OperationStatus.Done && !encoded.IsEmpty));

        zstandardFrameOpen = status == OperationStatus.NeedMoreData;

        if (status == OperationStatus.InvalidData)
        {
            throw Corrupt(HttpTransferMessages.BadContentEncoding);
        }
    }

    /// <summary>
    /// Decodes a gzip, zlib or raw deflate stream, whichever the first bytes call for.
    /// </summary>
    private IEnumerable<ReadOnlyMemory<byte>> DecodeDeflate(ReadOnlyMemory<byte> encoded)
    {
        encoded = ChooseOnceEnoughArrived(encoded);
        if (decompressor is null)
        {
            yield break;
        }

        head = [.. head, .. encoded.Span[..Math.Min(encoded.Length, Math.Max(0, HeadLength - head.Length))]];
        foreach (ReadOnlyMemory<byte> piece in FeedAndRead(encoded))
        {
            yield return piece;
        }

        if (heldLength > 0)
        {
            yield return TakeHeld();
        }

        if (failedCheck is not null)
        {
            throw Corrupt(failedCheck);
        }

        if (trailer is not null)
        {
            FindEndOnceFinished(encoded.Span);
            Carry(encoded.Span);
        }
    }

    /// <summary>
    /// Feeds <paramref name="encoded" /> to the decompression stream in the pieces
    /// <see cref="FeedLengths" /> gives, until a trailer check fails, and returns what it decodes.
    /// </summary>
    private IEnumerable<ReadOnlyMemory<byte>> FeedAndRead(ReadOnlyMemory<byte> encoded)
    {
        int fed = 0;
        foreach (int length in FeedLengths(encoded.Length).TakeWhile(_ => failedCheck is null))
        {
            input.Pending = encoded.Slice(fed, length);
            fed += length;
            fedTotal += length;
            foreach (ReadOnlyMemory<byte> piece in ReadAll(encoded, length == 1 ? encoded[..fed] : ReadOnlyMemory<byte>.Empty))
            {
                yield return piece;
            }
        }
    }

    /// <summary>
    /// Tells whether decoded bytes are held until the piece of the body they came from is decoded,
    /// rather than handed out as they are read: a <c>deflate</c> body's, zlib-wrapped or raw,
    /// because curl writes nothing a zlib call decoded when that call fails (STD-208, BL-6018).
    /// </summary>
    private bool HoldsDecoded() => coding == HttpContentCoding.Deflate;

    /// <summary>Hands out the decoded bytes <see cref="output" /> holds.</summary>
    private Memory<byte> TakeHeld()
    {
        Memory<byte> held = output.AsMemory(0, heldLength);
        heldLength = 0;
        handedOut = true;
        return held;
    }

    /// <summary>
    /// Splits <paramref name="length" /> encoded bytes into the pieces they are fed to the
    /// decompression stream in: the first and last <see cref="SinglyFedLength" /> one at a time,
    /// those between at once. The BCL streams drop what a read decoded when it fails, so a
    /// trailer, which ends a body or spans the read before, is fed alone: a checksum that
    /// fails then loses nothing decoded, as with curl (CGR-071, BL-3600).
    /// </summary>
    private static IEnumerable<int> FeedLengths(int length)
    {
        int head = Math.Min(length, SinglyFedLength);
        int tail = Math.Max(head, length - SinglyFedLength);
        for (int at = 0; at < head; at++)
        {
            yield return 1;
        }

        if (tail > head)
        {
            yield return tail - head;
        }

        for (int at = tail; at < length; at++)
        {
            yield return 1;
        }
    }

    /// <summary>
    /// Reads the decompression stream until it has decoded every byte fed to it.
    /// </summary>
    /// <param name="encoded">The encoded bytes of this piece of the body.</param>
    /// <param name="readSingly">
    /// The encoded bytes fed so far when the last was fed alone, to tell a failed trailer check
    /// from other corrupt data; empty otherwise.
    /// </param>
    private IEnumerable<ReadOnlyMemory<byte>> ReadAll(ReadOnlyMemory<byte> encoded, ReadOnlyMemory<byte> readSingly)
    {
        int read;
        while ((read = ReadDecoded(decompressor!, readSingly.Span)) > 0)
        {
            if (KeepDecoded(read))
            {
                yield return TakeHeld();
            }

            // GZipStream goes on to decode a second gzip member; stop before it does.
            if (decompressor is GZipStream)
            {
                FindEnd(encoded.Span);
            }
        }

        // A trailer fed alone decodes nothing, and the next bytes can start a member
        // GZipStream fails on; find the end before they are fed. Before anything is decoded
        // the trailer sought is all zeros, which compressed zeros can hold.
        if (GZipMemberMayHaveEnded())
        {
            FindEnd(encoded.Span);
        }
    }

    /// <summary>
    /// Records the <paramref name="read" /> bytes just decoded into <see cref="output" />, and
    /// tells whether the bytes it holds are to be handed out now.
    /// </summary>
    private bool KeepDecoded(int read)
    {
        fedAtLastOutput = fedTotal;
        trailer?.Append(output.AsSpan(heldLength, read));
        heldLength += read;
        return !HoldsDecoded() || heldLength == OutputSize;
    }

    /// <summary>
    /// Tells whether a gzip member that has decoded something, with no trailer check failed,
    /// may have ended in the bytes fed so far.
    /// </summary>
    private bool GZipMemberMayHaveEnded() =>
        decompressor is GZipStream && fedAtLastOutput is not null && failedCheck is null;

    /// <summary>
    /// Holds the first bytes until there are enough to choose the decompression stream, and
    /// returns the bytes to decode: none while they are held, then every byte held.
    /// </summary>
    private ReadOnlyMemory<byte> ChooseOnceEnoughArrived(ReadOnlyMemory<byte> encoded)
    {
        if (decompressor is not null)
        {
            return encoded;
        }

        start = [.. start, .. encoded.Span];
        decompressor = Choose(start);
        if (decompressor is null)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        byte[] held = start;
        start = [];
        return held;
    }

    /// <summary>
    /// Keeps the last encoded bytes, as many as the trailer can have begun in before the next
    /// encoded bytes.
    /// </summary>
    private void Carry(ReadOnlySpan<byte> encoded)
    {
        carried = [.. carried, .. encoded];
        carried = carried[Math.Max(0, carried.Length - trailer!.CarriedLength)..];
    }

    /// <summary>
    /// Chooses the decompression stream the first bytes call for, or none while there are
    /// too few of them to tell.
    /// </summary>
    private Stream? Choose(ReadOnlySpan<byte> first) =>
        coding == HttpContentCoding.Gzip ? ChooseForGzip(first) : ChooseForDeflate(first);

    private Stream? ChooseForGzip(ReadOnlySpan<byte> first)
    {
        if (first.Length < 2)
        {
            return null;
        }

        if (first[0] == GzipFirstByte && first[1] == GzipSecondByte)
        {
            return first.Length < 3 ? null : Gzip(first[2]);
        }

        return IsZLibHeader(first) ? ZLib(first[0]) : throw Corrupt(HttpTransferMessages.IncorrectHeaderCheck);
    }

    private Stream? ChooseForDeflate(ReadOnlySpan<byte> first)
    {
        if (first.Length < 2)
        {
            return null;
        }

        return IsZLibHeader(first) ? ZLib(first[0]) : RawDeflate(first);
    }

    /// <summary>
    /// Chooses a raw deflate stream for a <c>deflate</c> body without a zlib header, as curl
    /// does when zlib refuses the header, first failing with zlib's own text for a first block
    /// zlib refuses at once: a reserved block type, or a stored block whose length and its
    /// complement disagree (upstream test223, BL-1810).
    /// </summary>
    private DeflateStream? RawDeflate(ReadOnlySpan<byte> first)
    {
        int blockType = (first[0] >> 1) & 0x03;
        if (blockType == ReservedBlockType)
        {
            throw Corrupt(HttpTransferMessages.InvalidBlockType);
        }

        bool checkable = blockType switch
        {
            StoredBlockType => StoredHeaderIsChecked(first),
            DynamicBlockType => DynamicHeaderIsChecked(first),
            _ => true,
        };
        return checkable ? new DeflateStream(input, CompressionMode.Decompress) : null;
    }

    /// <summary>
    /// Throws zlib's text for a stored block whose length and its complement disagree; false while too few bytes have arrived to check.
    /// </summary>
    private static bool StoredHeaderIsChecked(ReadOnlySpan<byte> first)
    {
        if (first.Length < StoredBlockHeaderLength)
        {
            return false;
        }

        int length = first[1] | (first[2] << 8);
        int complement = first[3] | (first[4] << 8);
        return length == (~complement & 0xFFFF) ? true : throw Corrupt(HttpTransferMessages.InvalidStoredBlockLengths);
    }

    /// <summary>
    /// Throws zlib's text for a faulty dynamic block header; false while too few bytes have arrived to check.
    /// </summary>
    private static bool DynamicHeaderIsChecked(ReadOnlySpan<byte> first)
    {
        string? fault = DynamicHeaderFault(first, out bool complete);
        return fault is null ? complete : throw Corrupt(fault);
    }

    /// <summary>
    /// Applies zlib's checks of a dynamic block's header to the first bytes: the symbol counts
    /// and the code of code lengths (over-subscribed or incomplete). <paramref name="complete" />
    /// is false while too few bytes have arrived to check.
    /// </summary>
    private static string? DynamicHeaderFault(ReadOnlySpan<byte> first, out bool complete)
    {
        complete = false;
        if (first.Length * 8 < DynamicCountsEnd)
        {
            return null;
        }

        int hclen = ReadBits(first, 13, 4) + 4;
        if (ReadBits(first, 3, 5) + 257 > MaximumLengthSymbols || ReadBits(first, 8, 5) + 1 > MaximumDistanceSymbols)
        {
            complete = true;
            return HttpTransferMessages.TooManyLengthOrDistanceSymbols;
        }

        if (first.Length * 8 < DynamicCountsEnd + (hclen * 3))
        {
            return null;
        }

        complete = true;
        return CodeLengthCodeIsComplete(first, hclen) ? null : HttpTransferMessages.InvalidCodeLengthsSet;
    }

    /// <summary>
    /// Tells whether the 3-bit code lengths that follow the dynamic block's counts form a
    /// complete prefix code, or none at all, as zlib's table builder requires.
    /// </summary>
    private static bool CodeLengthCodeIsComplete(ReadOnlySpan<byte> first, int count)
    {
        Span<int> perLength = stackalloc int[8];
        for (int i = 0; i < count; i++)
        {
            perLength[ReadBits(first, DynamicCountsEnd + (i * 3), 3)]++;
        }

        int left = 1;
        for (int length = 1; length < perLength.Length; length++)
        {
            left = (left << 1) - perLength[length];
            if (left < 0)
            {
                return false;
            }
        }

        return left == 0 || perLength[1..].IndexOfAnyExcept(0) < 0;
    }

    private static int ReadBits(ReadOnlySpan<byte> bytes, int position, int count)
    {
        int value = 0;
        for (int i = 0; i < count; i++)
        {
            int bit = position + i;
            value |= ((bytes[bit >> 3] >> (bit & 7)) & 1) << i;
        }

        return value;
    }

    private GZipStream Gzip(byte method)
    {
        if (method != DeflateMethod)
        {
            throw Corrupt(HttpTransferMessages.UnknownCompressionMethod);
        }

        trailer = new HttpContentChecksumTrailer(isGzip: true);
        return new GZipStream(input, CompressionMode.Decompress);
    }

    private ZLibStream ZLib(byte methodAndInfo)
    {
        if ((methodAndInfo & 0x0F) != DeflateMethod)
        {
            throw Corrupt(HttpTransferMessages.UnknownCompressionMethod);
        }

        trailer = new HttpContentChecksumTrailer(isGzip: false);
        return new ZLibStream(input, CompressionMode.Decompress);
    }

    /// <summary>
    /// Applies zlib's header check: the first two bytes, read big-endian, are a multiple of 31.
    /// </summary>
    private static bool IsZLibHeader(ReadOnlySpan<byte> first) => ((first[0] << 8) | first[1]) % 31 == 0;

    /// <summary>
    /// Looks for the end of the stream once every byte of <paramref name="encoded" /> has been
    /// read: always for a gzip member, whose 8-byte trailer is not found by chance, and for a
    /// zlib stream, whose trailer is 4 bytes, only once the stream says it has finished.
    /// </summary>
    private void FindEndOnceFinished(ReadOnlySpan<byte> encoded)
    {
        if (decompressor is GZipStream || HasFinished(decompressor!))
        {
            FindEnd(encoded);
        }
    }

    /// <summary>
    /// Tells whether <paramref name="stream" /> has reached the end of its stream: one that
    /// has not reads its source again when read, and one that has does not.
    /// </summary>
    private bool HasFinished(Stream stream)
    {
        int reads = input.ReadCount;
        _ = ReadDecoded(stream, []);
        return input.ReadCount == reads;
    }

    /// <summary>
    /// Records the end of the stream when its trailer ends within <paramref name="encoded" />,
    /// and fails when bytes follow it.
    /// </summary>
    private void FindEnd(ReadOnlySpan<byte> encoded)
    {
        int end = ended ? -1 : trailer!.EndIn(carried, encoded);
        if (end < 0)
        {
            return;
        }

        ended = true;
        if (end < encoded.Length)
        {
            throw StartsAnotherGzipMember(encoded[end..]) ? MultiMemberGzip() : BytesAfterTheEnd();
        }
    }

    /// <summary>
    /// Tells whether the bytes after a gzip member's end, as far as they arrived in the same
    /// read, start another gzip member: curl 8.22.0 names that case only when both magic bytes
    /// are there, and a lone <c>1F</c> is any other trailing byte (measured, BL-2169 Notes).
    /// </summary>
    private bool StartsAnotherGzipMember(ReadOnlySpan<byte> after) =>
        decompressor is GZipStream && after.Length >= 2 && after[0] == GzipFirstByte && after[1] == GzipSecondByte;

    /// <summary>
    /// Reads the next decoded bytes into <see cref="output" />, after those it holds. A failed
    /// trailer check reads as no bytes and is kept in <see cref="failedCheck" />; any other
    /// corrupt data fails at once, and the held bytes are never handed out.
    /// </summary>
    private int ReadDecoded(Stream stream, ReadOnlySpan<byte> readSingly)
    {
        try
        {
            return stream.Read(output.AsSpan(heldLength));
        }
        catch (InvalidDataException)
        {
            failedCheck = CheckFailed(readSingly)
                ?? throw Corrupt(InBlockFault() ?? HttpTransferMessages.BadContentEncoding);
            return 0;
        }
    }

    /// <summary>
    /// Tells which trailer check failed when the stream failed on a byte fed alone after it had
    /// decoded something; a stream without a trailer, one that failed on bytes fed together,
    /// or one that decoded nothing has no such answer.
    /// </summary>
    private string? CheckFailed(ReadOnlySpan<byte> readSingly) =>
        readSingly.IsEmpty || fedAtLastOutput is not long last
            ? null
            : trailer?.CheckFailed([.. carried, .. readSingly], fedTotal - last);

    /// <summary>
    /// Names zlib's text for the fault in the deflate data the stream failed on, as far as the
    /// first <see cref="HeadLength" /> bytes hold it (STD-208, BL-6018). A <c>deflate</c> body that
    /// fails after its zlib header before handing out anything is read again as raw deflate from
    /// its first byte, as curl does, so its text is the raw one; once bytes are handed out curl
    /// stays with zlib, so the data after the header is walked. A gzip member's data starts after
    /// its 10-byte header (one with flag bits has no answer).
    /// </summary>
    private string? InBlockFault() => HttpDeflateFaultFinder.Find(DeflateDataInHead());

    /// <summary>The deflate data <see cref="head" /> holds, as <see cref="InBlockFault" /> reads it.</summary>
    private ReadOnlySpan<byte> DeflateDataInHead()
    {
        if (decompressor is GZipStream)
        {
            return GzipDataInHead();
        }

        return decompressor is ZLibStream && (handedOut || coding != HttpContentCoding.Deflate) ? head.AsSpan(ZLibHeaderLength) : head;
    }

    /// <summary>The deflate data after a plain 10-byte gzip header in <see cref="head" />; none after one with flag bits.</summary>
    private ReadOnlySpan<byte> GzipDataInHead() =>
        head.Length >= PlainGzipHeaderLength && head[3] == 0 ? head.AsSpan(PlainGzipHeaderLength) : [];

    private static HttpTransferException Corrupt(string message) => new(CurlExitCode.BadContentEncoding, message);

    private static HttpTransferException BytesAfterTheEnd() =>
        new(CurlExitCode.WriteError, HttpTransferMessages.ReceivedDataWriteFailed);

    private static HttpTransferException MultiMemberGzip() =>
        new(CurlExitCode.WriteError, HttpTransferMessages.MultiMemberGzipNotSupported);
}
