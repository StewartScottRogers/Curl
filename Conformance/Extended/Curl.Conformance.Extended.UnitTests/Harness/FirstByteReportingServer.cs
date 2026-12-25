using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.UnitTests.Harness;

/// <summary>Serves as <paramref name="inner" /> does, and tells whether curl's first byte has come.</summary>
/// <param name="inner">The server that serves the connection.</param>
internal sealed class FirstByteReportingServer(IReferenceServer inner) : IReferenceServer
{
    private volatile ReferenceConnection? served;

    /// <summary>Gets a value indicating whether <paramref name="inner" /> has read a byte from curl.</summary>
    public bool HasFirstByte => served?.ClientSent.Any(read => read.Length > 0) ?? false;

    /// <inheritdoc />
    public Task ServeAsync(ReferenceConnection connection, CancellationToken cancellationToken)
    {
        served = connection;
        return inner.ServeAsync(connection, cancellationToken);
    }
}
