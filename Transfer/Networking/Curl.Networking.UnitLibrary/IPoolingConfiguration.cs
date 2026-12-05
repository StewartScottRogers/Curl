using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A <see cref="PoolingConnector" /> configuration that tells the pool which of its settings
/// matter to one target, as curl compares TLS settings only for a connection that uses TLS and
/// refuses a cleartext HTTP connection to a transfer that requires TLS (<c>--ssl-reqd</c>).
/// A configuration that does not implement it is compared whole for every target.
/// </summary>
public interface IPoolingConfiguration
{
    /// <summary>
    /// Gives the part of this configuration that two connections must share for a connection opened
    /// for <paramref name="target" /> to carry a request for another target with the same key.
    /// </summary>
    /// <param name="target">The target a connection is asked for.</param>
    /// <returns>The part to compare, with <see cref="object.Equals(object?)" />.</returns>
    object? ComparedFor(ConnectTarget target);

    /// <summary>
    /// Gets whether a transfer to <paramref name="target" /> must open a connection of its own because
    /// none the pool holds can satisfy it, though it still puts that connection back in the pool.
    /// </summary>
    /// <param name="target">The target a connection is asked for.</param>
    /// <returns><see langword="true" /> to skip every pooled connection.</returns>
    bool RequiresNewConnectionFor(ConnectTarget target);
}
