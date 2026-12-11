using System.Net;
using Curl.Extended.Protocol.Redis.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Redis.Client;

/// <summary>
/// The Redis exchange over any byte transport (ADR-1079): <c>HELLO 3</c> (with <c>AUTH</c> when there are
/// credentials) to speak RESP3, <c>SELECT</c> when the URL names a database, then the command, its reply written to
/// the output by <see cref="RespReplyRendering"/>. An error reply to <c>HELLO</c> other than <c>NOAUTH</c> or
/// <c>WRONGPASS</c> falls back to RESP2 (ADR-1208); those two, or an error reply to <c>AUTH</c>, end with exit 67; any
/// other error reply, or a malformed reply, with exit 8. A <c>NOAUTH</c> or <c>WRONGPASS</c> error reply to <c>SELECT</c>
/// or the command itself (a server that accepted <c>HELLO</c> unauthenticated) also ends with exit 67.
/// </summary>
internal sealed class RedisClientFlow(IConnection transport, Stream output, ITransferProgress progress, CancellationToken cancellationToken)
{
    /// <summary>The user name <c>HELLO</c>'s <c>AUTH</c> sends when only a password is given, as <c>AUTH password</c> means.</summary>
    internal const string DefaultUserName = "default";

    private static readonly HashSet<string> PushAnsweredCommands = new(
        ["SUBSCRIBE", "PSUBSCRIBE", "SSUBSCRIBE", "UNSUBSCRIBE", "PUNSUBSCRIBE", "SUNSUBSCRIBE"],
        StringComparer.OrdinalIgnoreCase);

    private readonly RespReplyReader reader = new(transport, cancellationToken);

    /// <summary>The bytes written to the output so far.</summary>
    internal long BytesWritten { get; private set; }

    /// <summary>The body bytes (<c>-d</c> or <c>-T</c>) sent as the command's last argument: 0 until the command is written (BL-6715, ADR-1610).</summary>
    internal long BodyBytesSent { get; private set; }

    /// <summary>Runs the flow for <paramref name="command"/>, with <paramref name="body"/> as its last argument when there is one.</summary>
    internal async ValueTask RunAsync(RedisUrlCommand command, NetworkCredential? credentials, ReadOnlyMemory<byte>? body)
    {
        RespReply hello = await ExchangeAsync(HelloFor(credentials), "HELLO").ConfigureAwait(false);
        if (hello.IsError)
        {
            await FallBackToResp2Async(hello, credentials).ConfigureAwait(false);
        }

        if (command.Database is { } database)
        {
            ThrowIfError(await ExchangeAsync(RespCommandEncoding.Arguments("SELECT", database), "SELECT").ConfigureAwait(false), "SELECT");
        }

        RespReply reply = await ExchangeAsync(command.ArgumentsWith(body), command.Name, body?.Length ?? 0).ConfigureAwait(false);
        ThrowIfError(reply, command.Name);
        await WriteOutputAsync(RespReplyRendering.Render(reply)).ConfigureAwait(false);
    }

    /// <summary>Gives <c>HELLO 3</c>, with <c>AUTH</c> and the user name (or <see cref="DefaultUserName"/>) and password when there are credentials.</summary>
    internal static IReadOnlyList<byte[]> HelloFor(NetworkCredential? credentials) => credentials is null
        ? RespCommandEncoding.Arguments("HELLO", "3")
        : RespCommandEncoding.Arguments("HELLO", "3", "AUTH", credentials.UserName.Length == 0 ? DefaultUserName : credentials.UserName, credentials.Password);

    /// <summary>
    /// Gives RESP2's <c>AUTH</c> (ADR-1208): <c>AUTH password</c> when no user name is given, as a server older than
    /// Redis 6 takes only the password, and <c>AUTH user password</c> otherwise.
    /// </summary>
    internal static IReadOnlyList<byte[]> AuthFor(NetworkCredential credentials) => credentials.UserName.Length == 0
        ? RespCommandEncoding.Arguments("AUTH", credentials.Password)
        : RespCommandEncoding.Arguments("AUTH", credentials.UserName, credentials.Password);

    /// <summary>
    /// Handles an error reply to <c>HELLO</c> (ADR-1208): <c>NOAUTH</c> or <c>WRONGPASS</c> ends with exit 67; any other
    /// error is a server that does not speak RESP3, so the flow goes on in RESP2, first authenticating with
    /// <see cref="AuthFor"/> when there are credentials, an error reply to which ends with exit 67.
    /// </summary>
    private async ValueTask FallBackToResp2Async(RespReply hello, NetworkCredential? credentials)
    {
        if (IsLoginRefusal(hello.Text))
        {
            throw new RedisClientException(CurlExitCode.LoginDenied, RedisClientMessages.ServerError("HELLO", hello.Text));
        }

        if (credentials is not null)
        {
            RespReply auth = await ExchangeAsync(AuthFor(credentials), "AUTH").ConfigureAwait(false);
            if (auth.IsError)
            {
                throw new RedisClientException(CurlExitCode.LoginDenied, RedisClientMessages.ServerError("AUTH", auth.Text));
            }
        }
    }

    private static bool IsLoginRefusal(string errorText) =>
        errorText.StartsWith("NOAUTH", StringComparison.Ordinal) || errorText.StartsWith("WRONGPASS", StringComparison.Ordinal);

    private static void ThrowIfError(RespReply reply, string command)
    {
        if (reply.IsError)
        {
            throw new RedisClientException(
                IsLoginRefusal(reply.Text) ? CurlExitCode.LoginDenied : CurlExitCode.WeirdServerReply,
                RedisClientMessages.ServerError(command, reply.Text));
        }
    }

    private async ValueTask<RespReply> ExchangeAsync(IReadOnlyList<byte[]> arguments, string command, long bodyBytes = 0)
    {
        try
        {
            await transport.WriteAsync(RespCommandEncoding.Encode(arguments), cancellationToken).ConfigureAwait(false);
            await transport.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new RedisClientException(CurlExitCode.SendError, RedisClientMessages.SendFailed(command));
        }

        BodyBytesSent += bodyBytes;

        return await ReceiveAsync(command).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the command's reply, dropping every push frame before it: pushes are out of band and never a
    /// command's reply (RESP3 "Push type", BL-4600). The one exception: after <c>HELLO 3</c> the server answers
    /// <c>SUBSCRIBE</c>, <c>PSUBSCRIBE</c>, <c>SSUBSCRIBE</c>, <c>UNSUBSCRIBE</c>, <c>PUNSUBSCRIBE</c> and
    /// <c>SUNSUBSCRIBE</c> only with a push frame whose first element names the command, and that frame is the
    /// reply (BL-4679).
    /// </summary>
    private async ValueTask<RespReply> ReceiveAsync(string command)
    {
        RespReply reply;
        do
        {
            reply = await ReceiveFrameAsync().ConfigureAwait(false);
        }
        while (reply.Kind == RespReplyKind.Push && !IsPushReplyTo(reply, command));

        return reply;
    }

    private static bool IsPushReplyTo(RespReply push, string command) =>
        PushAnsweredCommands.Contains(command)
        && push.Elements.Count > 0
        && string.Equals(push.Elements[0].Text, command, StringComparison.OrdinalIgnoreCase);

    private async ValueTask<RespReply> ReceiveFrameAsync()
    {
        try
        {
            return await reader.ReadAsync().ConfigureAwait(false)
                ?? throw new RedisClientException(CurlExitCode.RecvError, RedisClientMessages.Disconnected);
        }
        catch (FormatException malformed)
        {
            throw new RedisClientException(CurlExitCode.WeirdServerReply, malformed.Message);
        }
        catch (IOException)
        {
            throw new RedisClientException(CurlExitCode.RecvError, RedisClientMessages.Disconnected);
        }
    }

    private async ValueTask WriteOutputAsync(byte[] rendered)
    {
        try
        {
            await output.WriteAsync(rendered, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new RedisClientException(CurlExitCode.WriteError, RedisClientMessages.OutputWriteFailed(rendered.Length));
        }

        BytesWritten += rendered.Length;
        progress.ReportDownloaded(BytesWritten, null);
    }
}
