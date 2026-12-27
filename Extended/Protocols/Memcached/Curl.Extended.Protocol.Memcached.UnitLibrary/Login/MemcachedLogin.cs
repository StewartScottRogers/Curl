using System.Net;
using System.Text;
using Curl.Extended.Protocol.Memcached.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Login;

/// <summary>
/// memcached's text login on a new connection, asked for first: <c>version</c>, and only when the server answers
/// <c>CLIENT_ERROR unauthenticated</c> the login, so a server without one never stores the password (ADR-2000).
/// </summary>
internal static class MemcachedLogin
{
    private static readonly byte[] Question = "version\r\n"u8.ToArray();

    /// <summary>Whether the name and password can be sent: neither empty, neither holding a space or a control character.</summary>
    internal static bool CanSend(NetworkCredential credentials) => IsOneWord(credentials.UserName) && IsOneWord(credentials.Password);

    /// <summary>Gives the request that logs in: <c>set auth 0 0 length</c>, then the name, a space and the password.</summary>
    internal static byte[] RequestFor(NetworkCredential credentials)
    {
        byte[] data = Encoding.UTF8.GetBytes($"{credentials.UserName} {credentials.Password}");
        return [.. Encoding.ASCII.GetBytes($"set auth 0 0 {data.Length}\r\n"), .. data, .. "\r\n"u8];
    }

    /// <summary>
    /// Asks whether the server wants a login and, only if it does, logs in. Any other answer than <c>VERSION</c> or
    /// <c>CLIENT_ERROR unauthenticated</c> ends the transfer with the password unsent.
    /// </summary>
    internal static async ValueTask RunAsync(IConnection connection, MemcachedReplyReader reader, NetworkCredential credentials, CancellationToken cancellationToken)
    {
        string answer = await AskAsync(connection, reader, Question, cancellationToken).ConfigureAwait(false);
        if (answer.StartsWith("VERSION ", StringComparison.Ordinal))
        {
            return;
        }

        if (answer != MemcachedReply.Unauthenticated)
        {
            throw MemcachedReply.FailureOf(answer);
        }

        string verdict = await AskAsync(connection, reader, RequestFor(credentials), cancellationToken).ConfigureAwait(false);
        if (verdict != "STORED")
        {
            // The server's text is not repeated: it could hold the password.
            throw new MemcachedReplyException(CurlExitCode.LoginDenied, "The memcached server refused the login");
        }
    }

    private static bool IsOneWord(string text) => text.Length > 0 && !text.Any(character => character == ' ' || char.IsControl(character));

    private static async ValueTask<string> AskAsync(IConnection connection, MemcachedReplyReader reader, byte[] request, CancellationToken cancellationToken)
    {
        await connection.WriteAsync(request, cancellationToken).ConfigureAwait(false);
        await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadLineAsync().ConfigureAwait(false);
    }
}
