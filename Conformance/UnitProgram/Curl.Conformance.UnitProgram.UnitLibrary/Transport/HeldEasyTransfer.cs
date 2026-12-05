using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.ConnectOnly;
using Curl.Api.EngineContracts.Headers;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Api.Info;
using Curl.Api.Options;

namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// An easy transfer whose perform never ends on its own: it waits for its cancellation, so a multi handle holds it
/// running, with the options it was given, until it is removed. It is the running transfer the port of <c>unit3230</c>
/// puts a timeout on. Everything of an easy transfer a multi handle does not ask of a running one is not supported.
/// </summary>
public sealed class HeldEasyTransfer : IEasyTransfer
{
    /// <inheritdoc />
    public EasyOptions Options { get; set; } = new();

    /// <inheritdoc />
    public TransferInfo Info => throw new NotSupportedException();

    /// <inheritdoc />
    public string ErrorText => throw new NotSupportedException();

    /// <inheritdoc />
    public ITransferHeaders Headers => throw new NotSupportedException();

    /// <inheritdoc />
    public IEasyWebSocket WebSocket => throw new NotSupportedException();

    /// <inheritdoc />
    public IConnectOnlyConnection Connection => throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask<CurlCode> PerformAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource<CurlCode> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        cancellationToken.Register(static state => ((TaskCompletionSource<CurlCode>)state!).TrySetCanceled(), held);
        return new ValueTask<CurlCode>(held.Task);
    }

    /// <inheritdoc />
    public IEasyTransfer Duplicate() => throw new NotSupportedException();

    /// <inheritdoc />
    public void Reset() => throw new NotSupportedException();

    /// <inheritdoc />
    public CurlCode Pause(CurlPause directions) => throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask<CurlCode> UpkeepAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
