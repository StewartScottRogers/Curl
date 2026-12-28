namespace Curl.Protocol.Abstractions;

/// <summary>
/// The phase a pending connect is in, told by the connector as it changes, so a caller whose time limit ends the
/// connect knows at that moment how to word it, however long the connector then takes to end (BL-7551, ADR-2019).
/// </summary>
/// <remarks>A connector that reports nothing leaves the phase at <see cref="ConnectPhase.Dialling" />.</remarks>
public sealed class ConnectPhaseProgress
{
    private volatile ConnectPhase _phase;

    /// <summary>Gets the phase reported last.</summary>
    public ConnectPhase Phase => _phase;

    /// <summary>Records that the connect has entered <paramref name="phase" />.</summary>
    /// <param name="phase">The phase.</param>
    public void ReportEntered(ConnectPhase phase) => _phase = phase;
}
