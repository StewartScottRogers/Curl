using System.Net;
using Curl.Extended.Protocol.Memcached.Login;
using Curl.Extended.Protocol.Memcached.Url;
using Curl.Extended.Protocol.Memcached.Wire;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

/// <summary>
/// One command on one connection: sends the request, reads the whole reply and writes it out. The connection is kept for
/// the next URL only when the reply ended where the protocol says it does: success, a missing key or an item not stored.
/// </summary>
internal sealed class MemcachedExchange(IConnection connection, CancellationToken cancellationToken)
{
    private readonly MemcachedReplyReader reader = new(connection, cancellationToken);

    /// <summary>Logs in when <paramref name="login" /> is given, runs <paramref name="command" /> and gives how the transfer ended.</summary>
    internal async ValueTask<TransferResult> RunAsync(MemcachedUrlCommand command, byte[] request, long dataLength, Stream output, ITransferProgress progress, NetworkCredential? login)
    {
        TransferReport report = new() { UploadSize = dataLength, UploadSizeIsFinal = true };
        try
        {
            await LogInAsync(login).ConfigureAwait(false);
            await SendAsync(request).ConfigureAwait(false);
            byte[] reply = await ReceiveAsync(command).ConfigureAwait(false);
            KeepWhenDrained();
            await WriteAsync(output, reply).ConfigureAwait(false);
            progress.ReportDownloaded(reply.Length, null);
            return TransferResult.Success(reply.Length) with { Report = report with { DownloadSize = reply.Length } };
        }
        catch (MemcachedReplyException failure)
        {
            if (failure.ExitCode is CurlExitCode.RemoteFileNotFound or CurlExitCode.UploadFailed)
            {
                KeepWhenDrained();
            }

            return TransferResult.Failure(failure.ExitCode, ServerTextEscaping.EscapeControlCharacters(failure.Message)) with { Report = report };
        }
    }

    private async ValueTask LogInAsync(NetworkCredential? login)
    {
        if (login is null)
        {
            return;
        }

        try
        {
            await MemcachedLogin.RunAsync(connection, reader, login, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new MemcachedReplyException(CurlExitCode.RecvError, "Failed logging in to memcached");
        }
    }

    private async ValueTask SendAsync(byte[] request)
    {
        try
        {
            await connection.WriteAsync(request, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new MemcachedReplyException(CurlExitCode.SendError, "Failed sending the memcached command");
        }
    }

    private async ValueTask<byte[]> ReceiveAsync(MemcachedUrlCommand command)
    {
        try
        {
            return await MemcachedReply.ReadAsync(reader, command).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new MemcachedReplyException(CurlExitCode.RecvError, "Failed receiving the memcached reply");
        }
    }

    private static async ValueTask WriteAsync(Stream output, byte[] reply)
    {
        try
        {
            await output.WriteAsync(reply).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new MemcachedReplyException(CurlExitCode.WriteError, "Failure writing output to destination");
        }
    }

    private void KeepWhenDrained()
    {
        if (reader.IsDrained)
        {
            connection.MarkReusable();
        }
    }
}
