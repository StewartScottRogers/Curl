using Curl.Api.Codes;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.LibTest.UnitTests;

/// <summary>
/// An <see cref="IEasyWebSocket"/> that plays libcurl's side of a <see cref="LibTestSocketPair"/> from a script: each
/// send answers the next of <see cref="Sends"/> and each receive the next of <see cref="Receives"/>, first writing that
/// entry's wire bytes on <see cref="Connection"/>, the pair's libcurl end, for the program's server to read. A send
/// with no script left answers <see cref="UnscriptedSend"/> (all of it, writing nothing, unless set) and a receive
/// with none left answers <see cref="CurlCode.Again"/>.
/// </summary>
internal sealed class PairScriptedWebSocket : IEasyWebSocket
{
    /// <summary>Gets or sets the pair end the wire bytes go on; the fake engine's perform sets it.</summary>
    public IConnection? Connection { get; set; }

    public Queue<(CurlCode Code, int Taken, byte[] Wire)> Sends { get; } = new();

    public Queue<(CurlCode Code, byte[] Wire)> Receives { get; } = new();

    /// <summary>Gets or sets what a send answers once <see cref="Sends"/> is empty; <see langword="null"/> takes the whole buffer.</summary>
    public CurlCode? UnscriptedSend { get; set; }

    /// <summary>Gets every send's buffer length and flags, in order.</summary>
    public List<(int Length, long FragmentSize, CurlWebSocketFlags Flags)> Sent { get; } = [];

    /// <summary>Gets how many receives were made.</summary>
    public int ReceiveCount { get; private set; }

    public CurlWebSocketFrame? CurrentFrame => null;

    public async ValueTask<CurlWebSocketReceiveResult> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        ReceiveCount++;
        (CurlCode code, byte[] wire) = Receives.Count > 0 ? Receives.Dequeue() : (CurlCode.Again, []);
        await WriteWireAsync(wire, cancellationToken);
        return new CurlWebSocketReceiveResult(code, 0, default);
    }

    public async ValueTask<CurlWebSocketSendResult> SendAsync(ReadOnlyMemory<byte> buffer, long fragmentSize, CurlWebSocketFlags flags, CancellationToken cancellationToken)
    {
        Sent.Add((buffer.Length, fragmentSize, flags));
        (CurlCode code, int taken, byte[] wire) = Sends.Count > 0
            ? Sends.Dequeue()
            : (UnscriptedSend ?? CurlCode.Ok, UnscriptedSend is null ? buffer.Length : 0, []);
        await WriteWireAsync(wire, cancellationToken);
        return new CurlWebSocketSendResult(code, taken);
    }

    public ValueTask<CurlCode> StartFrameAsync(CurlWebSocketFlags flags, long frameLength, CancellationToken cancellationToken) => throw new NotSupportedException();

    private async ValueTask WriteWireAsync(byte[] wire, CancellationToken cancellationToken)
    {
        if (wire.Length > 0)
        {
            await Connection!.WriteAsync(wire, cancellationToken);
        }
    }
}
