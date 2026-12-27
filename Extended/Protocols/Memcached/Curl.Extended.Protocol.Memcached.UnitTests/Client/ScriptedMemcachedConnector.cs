using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

/// <summary>A fake <see cref="IConnector"/> that records the targets it is asked for and returns a set result.</summary>
internal sealed class ScriptedMemcachedConnector(ConnectResult result) : IConnector
{
    public List<ConnectTarget> Targets { get; } = [];

    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        Targets.Add(target);
        return ValueTask.FromResult(result);
    }
}
