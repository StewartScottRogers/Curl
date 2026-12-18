using System.Diagnostics.CodeAnalysis;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.LibTest;

/// <summary>
/// The socket pairs a ported program makes in place of <c>socketpair()</c> (upstream lib2313's
/// <c>CURL_SOCKETPAIR</c>): each <see cref="LibTestSocketPair"/> is in memory, its libcurl end standing under a socket
/// number the program's open-socket callback returns. The harness hands this table to the program's engine as its
/// supplied sockets, so the engine takes that end as the transfer's connection (ADR-1652, BL-6866).
/// </summary>
public sealed class LibTestSocketPairs : ISuppliedSocketConnections
{
    /// <summary>The number the first pair's libcurl end stands under; each later pair's is one more.</summary>
    public const int FirstSocketNumber = 23130;

    private readonly Dictionary<nint, IConnection> untaken = [];

    private readonly Lock gate = new();

    private int nextSocketNumber = FirstSocketNumber;

    /// <summary><c>socketpair()</c>: makes a connected pair whose libcurl end the engine takes when given its number.</summary>
    /// <returns>The pair.</returns>
    public LibTestSocketPair Create()
    {
        lock (gate)
        {
            LibTestSocketPair pair = new(nextSocketNumber++);
            untaken.Add(pair.LibcurlSocket, pair.LibcurlEnd);
            return pair;
        }
    }

    /// <inheritdoc/>
    public bool TryTakeConnection(nint socket, [NotNullWhen(true)] out IConnection? connection)
    {
        lock (gate)
        {
            return untaken.Remove(socket, out connection);
        }
    }
}
