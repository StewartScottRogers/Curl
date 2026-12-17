using System.Diagnostics.CodeAnalysis;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// The connections that socket numbers an application made stand for, where no operating system socket is behind
/// them: the conformance harness's in-memory socket pairs, whose one end an upstream libtest program returns from
/// <c>CURLOPT_OPENSOCKETFUNCTION</c> (upstream lib2313's <c>socketpair</c>). An engine that dials through such a
/// harness asks this for the socket the open-socket callback returned and, when it names one, uses that connection
/// as the transfer's, as libcurl uses the socket the callback returns (ADR-1652).
/// </summary>
public interface ISuppliedSocketConnections
{
    /// <summary>
    /// Takes the connection <paramref name="socket" /> stands for, so it is handed out at most once.
    /// </summary>
    /// <param name="socket">The socket number the open-socket callback returned.</param>
    /// <param name="connection">The connection, when the number names one.</param>
    /// <returns>Whether the number named a connection not yet taken.</returns>
    bool TryTakeConnection(nint socket, [NotNullWhen(true)] out IConnection? connection);
}
