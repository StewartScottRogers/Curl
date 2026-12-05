using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp.Fakes;

/// <summary>
/// An <see cref="IConnectionListener" /> that binds the first port of the requested range that no
/// listening connection it handed out still holds, as the operating system does, and answers
/// <c>bind() failed, ran out of ports</c> when every port of the range is held.
/// </summary>
public sealed class PortInUseListener : IConnectionListener
{
    private readonly List<ScriptedPendingConnection> bound = [];

    /// <summary>Gets every target asked for, in order.</summary>
    public List<ListenTarget> Targets { get; } = [];

    /// <summary>Gets every listening connection handed out, in order.</summary>
    public IReadOnlyList<ScriptedPendingConnection> Bound => bound;

    /// <inheritdoc />
    public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken)
    {
        Targets.Add(target);
        for (int port = target.LowPort; port <= target.HighPort; port++)
        {
            if (!bound.Any(held => !held.IsDisposed && ((IPEndPoint)held.LocalEndPoint).Port == port))
            {
                ScriptedPendingConnection listening = new(new IPEndPoint(target.Address, port), null);
                bound.Add(listening);
                return ValueTask.FromResult(ListenResult.Listening(listening));
            }
        }

        return ValueTask.FromResult(ListenResult.Failed(CurlExitCode.FtpPortFailed, "bind() failed, ran out of ports"));
    }
}
