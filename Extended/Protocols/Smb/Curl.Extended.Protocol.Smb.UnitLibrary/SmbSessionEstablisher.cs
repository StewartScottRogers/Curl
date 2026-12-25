using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Opens an SMBv1 session over a connection as curl 8.21.0 does (ADR-0200): sends the
/// negotiate request, answers the negotiate response's challenge with a session setup
/// carrying NTLMv1 responses, and takes the UID the session setup response assigns.
/// </summary>
/// <param name="connection">The connection to the server, already open (and in TLS for <c>smbs</c>).</param>
/// <param name="reader">Reads the server's messages from <paramref name="connection" />.</param>
/// <param name="operatingSystem">curl's host triple, sent in the session setup.</param>
/// <param name="transferLog">
/// Where the negotiate and session setup are logged; <see langword="null" />, the default, for
/// nowhere.
/// </param>
internal sealed class SmbSessionEstablisher(
    IConnection connection,
    SmbMessageReader reader,
    string operatingSystem,
    SmbTransferLog? transferLog = null)
{
    private readonly SmbTransferLog log = transferLog ?? SmbTransferLog.None;

    /// <summary>Gets a value indicating whether a name of this transfer is UTF-8 outside ASCII (ADR-1745).</summary>
    public bool HasUnicodeNames { get; init; }

    /// <summary>Gets a value indicating whether the negotiate response offered <c>CAP_UNICODE</c>.</summary>
    public bool ServerTakesUnicode { get; private set; }

    /// <summary>
    /// Negotiates and sets up the session.
    /// </summary>
    /// <param name="password">The password the NTLMv1 responses are computed from.</param>
    /// <param name="identity">The user and domain to send.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>
    /// The UID and no failure once the server accepts the session setup; otherwise the
    /// failure curl reports: exit 55 for a request the connection could not send, exit 56
    /// for a reply it could not receive or a malformed frame, exit 7 for a refused or short
    /// negotiate response, exit 63 for a session setup that would pass 1024 bytes, and
    /// exit 67 for a refused session setup.
    /// </returns>
    public async ValueTask<(ushort UserId, TransferResult? Failure)> EstablishAsync(
        string password,
        SmbIdentity identity,
        CancellationToken cancellationToken)
    {
        SmbReceivedMessage negotiate = await SendAsync(SmbNegotiateRequest.Encode(), cancellationToken).ConfigureAwait(false)
            ?? await reader.ReceiveAsync(cancellationToken).ConfigureAwait(false);
        if (negotiate.Bytes is null)
        {
            return (0, ExchangeFailure(negotiate));
        }

        if (!SmbNegotiateResponse.TryRead(negotiate.Bytes, out SmbNegotiateResponse? response))
        {
            log.Refused("negotiate", SmbMessageHeader.ReadStatus(negotiate.Bytes));
            return (0, TransferResult.Failure(CurlExitCode.CouldntConnect, SmbMessages.NegotiateFailed));
        }

        log.Negotiated();
        ServerTakesUnicode = response!.TakesUnicode;
        byte[]? setup = SmbSessionSetupRequest.Encode(password, identity, operatingSystem, response, HasUnicodeNames && ServerTakesUnicode);
        if (setup is null)
        {
            return (0, TransferResult.Failure(CurlExitCode.FilesizeExceeded, SmbMessages.MessageTooLarge));
        }

        return await ReadSetupResponseAsync(setup, cancellationToken).ConfigureAwait(false);
    }

    private static TransferResult ExchangeFailure(SmbReceivedMessage message) =>
        TransferResult.Failure(message.ExitCode, message.ErrorMessage!);

    private async ValueTask<(ushort UserId, TransferResult? Failure)> ReadSetupResponseAsync(byte[] setup, CancellationToken cancellationToken)
    {
        SmbReceivedMessage setupResponse = await SendAsync(setup, cancellationToken).ConfigureAwait(false)
            ?? await reader.ReceiveAsync(cancellationToken).ConfigureAwait(false);
        if (setupResponse.Bytes is null)
        {
            return (0, ExchangeFailure(setupResponse));
        }

        uint status = SmbMessageHeader.ReadStatus(setupResponse.Bytes);
        if (status != 0)
        {
            log.Refused("session setup", status);
            return (0, TransferResult.Failure(CurlExitCode.LoginDenied, SmbMessages.LoginDenied));
        }

        ushort userId = SmbMessageHeader.ReadUserId(setupResponse.Bytes);
        log.SessionSetUp(userId);
        return (userId, null);
    }

    // Null once sent; the exit 55 failure when the connection threw, as smb_send returns it.
    private async ValueTask<SmbReceivedMessage?> SendAsync(byte[] message, CancellationToken cancellationToken)
    {
        try
        {
            await connection.WriteAsync(message, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (IOException exception)
        {
            return SmbIoFailures.SendFailed(exception);
        }
    }
}
