using Curl.Extended.Protocol.Coap.Client;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Blockwise;

/// <summary>
/// Carries a request whose payload or response is larger than one block across several exchanges
/// (RFC 7959, ADR-1057, ADR-1816). A payload larger than 1024 bytes (SZX 6) goes out in Block1 blocks, the next
/// after each 2.31 Continue, or after another 2.xx whose Block1 names the block just sent (a stateless server, section
/// 2.3), at the smaller size that Block1 asks for; any other answer before the last block ends the upload and is told
/// in <see cref="UploadStoppedEarly" />. A 4.13 Request Entity Too
/// Large whose Block1 asks for a smaller size starts the payload again at that size. A response with
/// Block2 is then fetched block after block, at the size the server chooses, by repeating the request
/// without payload with Block2 naming the next block, and given as one response whose payload is every
/// block once, in order; a block whose ETag differs from the first block's fails the transfer rather than mix two representations.
/// An answer to a later block request that carries no Block2 (ADR-1870), or whose response class is not the first
/// answer's, such as an error in place of a block (ADR-1864), ends the download and is told in
/// <see cref="DownloadStoppedEarly" />. Each message takes the next Message ID; all keep the request's token.
/// </summary>
/// <param name="exchange">Sends one confirmable message and gives its response.</param>
internal sealed class CoapBlockwiseTransfer(Func<CoapMessage, CancellationToken, ValueTask<CoapMessage>> exchange)
{
    /// <summary>The size exponent the first block uses: 1024 bytes.</summary>
    public const int DefaultSizeExponent = CoapBlockValue.MaximumSizeExponent;

    private ushort messageId;

    /// <summary>
    /// Gets what to report when the server's answer ended the upload before every block was sent, or
    /// <see langword="null" /> when the whole payload went.
    /// </summary>
    public string? UploadStoppedEarly { get; private set; }

    /// <summary>
    /// Gets what to report when the answer to a later block request was not the next block, so the blocks already joined
    /// are not in the response; <see langword="null" /> otherwise.
    /// </summary>
    public string? DownloadStoppedEarly { get; private set; }

    /// <summary>Sends <paramref name="request" /> block-wise as its payload needs and gives its whole response.</summary>
    /// <param name="request">The request, with its whole payload.</param>
    /// <param name="cancellationToken">Cancels the transfer.</param>
    /// <returns>The final response, its payload every Block2 block joined; or, under <see cref="DownloadStoppedEarly" />, the answer that was not the next block, as it came.</returns>
    /// <exception cref="CoapException">The server sent a block out of order, a short block, the same block over again, a block whose ETag differs from the first block's or an invalid block option (exit 56), or an exchange failed.</exception>
    public async ValueTask<CoapMessage> RunAsync(CoapMessage request, CancellationToken cancellationToken)
    {
        messageId = request.MessageId;
        CoapMessage response = await SendPayloadAsync(request, cancellationToken).ConfigureAwait(false);
        return await ReceivePayloadAsync(request, response, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<CoapMessage> SendPayloadAsync(CoapMessage request, CancellationToken stop)
    {
        byte[] payload = request.Payload;
        int sizeExponent = DefaultSizeExponent;
        int offset = 0;
        while (true)
        {
            int size = SizeOf(sizeExponent);
            int length = Math.Min(size, payload.Length - offset);
            bool more = offset + length < payload.Length;
            CoapMessage response = await ExchangeAsync(request, Block1Options(offset, size, more, sizeExponent), payload[offset..(offset + length)], stop).ConfigureAwait(false);
            int asked = BlockOf(response, CoapOptionNumber.Block1)?.SizeExponent ?? sizeExponent;
            if (response.Code == CoapCode.RequestEntityTooLarge && asked < sizeExponent)
            {
                sizeExponent = asked;
                offset = 0;
                continue;
            }

            if (!more)
            {
                return response;
            }

            if (!AsksForNextBlock(response, offset / size))
            {
                UploadStoppedEarly = $"CoAP server answered {response.Code} after {offset + length} of {payload.Length} bytes: the upload is incomplete";
                return response;
            }

            offset += length;
            sizeExponent = Math.Min(sizeExponent, asked);
        }
    }

    // 2.31 Continue, or a stateless server's success for this one block (RFC 7959 section 2.3, Figure 8).
    private static bool AsksForNextBlock(CoapMessage response, int blockNumber) =>
        response.Code == CoapCode.Continue
        || (response.Code.Class == 2 && BlockOf(response, CoapOptionNumber.Block1)?.Number == blockNumber);

    /// <summary>Gives no Block1 option for a payload that fits one block whole, else the Block1 option for the block at <paramref name="offset" />.</summary>
    private static CoapOption[] Block1Options(int offset, int size, bool more, int sizeExponent) =>
        offset == 0 && !more ? [] : [BlockOption(CoapOptionNumber.Block1, offset / size, more, sizeExponent)];

    private async ValueTask<CoapMessage> ReceivePayloadAsync(CoapMessage request, CoapMessage response, CancellationToken stop)
    {
        var body = new MemoryStream();
        byte[]? etag = ETagOf(response);
        int responseClass = response.Code.Class;
        int repeats = 0;
        while (BlockOf(response, CoapOptionNumber.Block2) is { } block && response.Code.Class == responseClass)
        {
            RefuseAnotherRepresentation(response, block, etag);
            repeats = Join(body, block, response.Payload, repeats);
            if (!block.More && repeats == 0)
            {
                return response with { Payload = body.ToArray() };
            }

            CoapOption block2 = BlockOption(CoapOptionNumber.Block2, (int)(body.Length / block.Size), false, block.SizeExponent);
            response = await ExchangeAsync(request, [block2], [], stop).ConfigureAwait(false);
        }

        NoteAnEarlyStop(response, body.Length);
        return response;
    }

    private void NoteAnEarlyStop(CoapMessage response, long joined)
    {
        if (joined > 0)
        {
            DownloadStoppedEarly = $"CoAP server answered {response.Code} {DifferenceFromABlock(response)} after {joined} bytes: the download is incomplete";
        }
    }

    /// <summary>Says why an answer to a later block request is not the next block: it has no Block2, or it has one but another response class.</summary>
    private static string DifferenceFromABlock(CoapMessage response) =>
        BlockOf(response, CoapOptionNumber.Block2) is null ? "without Block2" : "in place of a block";

    private static void RefuseAnotherRepresentation(CoapMessage response, CoapBlockValue block, byte[]? etag)
    {
        if (!ETagOf(response).AsSpan().SequenceEqual(etag))
        {
            throw new CoapException(CurlExitCode.RecvError, $"CoAP server sent block {block.Number} of a different representation (its ETag changed)");
        }
    }

    // Gives how many answers in a row have now added nothing. One is asked past; a server that goes on repeating would
    // be asked for the same block for ever (EXT-329).
    private static int Join(MemoryStream body, CoapBlockValue block, byte[] payload, int repeats)
    {
        if (Append(body, block, payload))
        {
            return 0;
        }

        return repeats == 0
            ? 1
            : throw new CoapException(CurlExitCode.RecvError, $"CoAP server sent block {block.Number} again in place of the next block");
    }

    /// <summary>Writes the part of a block's payload not yet in <paramref name="body" />, so a repeated block is written once.</summary>
    /// <returns>Whether the block takes the download on: it starts where the body ends, or reaches past it.</returns>
    private static bool Append(MemoryStream body, CoapBlockValue block, byte[] payload)
    {
        long offset = (long)block.Number * block.Size;
        if (offset > body.Length || (block.More && payload.Length != block.Size))
        {
            throw new CoapException(CurlExitCode.RecvError, $"CoAP server sent block {block.Number} out of order or short");
        }

        int written = (int)(body.Length - offset);
        body.Write(payload, Math.Min(written, payload.Length), Math.Max(payload.Length - written, 0));
        return written == 0 || written < payload.Length;
    }

    private ValueTask<CoapMessage> ExchangeAsync(CoapMessage request, CoapOption[] blockOptions, byte[] payload, CancellationToken stop) =>
        exchange(request with { MessageId = messageId++, Options = [.. request.Options, .. blockOptions], Payload = payload }, stop);

    private static CoapBlockValue? BlockOf(CoapMessage response, int number)
    {
        CoapOption? option = response.Options.FirstOrDefault(candidate => candidate.Number == number);
        try
        {
            return option is null ? null : CoapBlockValue.Decode(option.Value);
        }
        catch (FormatException)
        {
            throw new CoapException(CurlExitCode.RecvError, "CoAP server sent an invalid block option");
        }
    }

    /// <summary>Gives the value of the response's ETag option, or null without one; blocks of one representation share it (RFC 7959 section 2.4).</summary>
    private static byte[]? ETagOf(CoapMessage response) => response.Options.FirstOrDefault(candidate => candidate.Number == CoapOptionNumber.ETag)?.Value;

    private static CoapOption BlockOption(int number, int blockNumber, bool more, int sizeExponent) =>
        new(number, new CoapBlockValue((uint)blockNumber, more, sizeExponent).Encode());

    private static int SizeOf(int sizeExponent) => 1 << (sizeExponent + 4);
}
