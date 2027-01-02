namespace Curl.Protocol.Abstractions;

/// <summary>The named groups <c>--curves</c>, or the system's settings, have a handler's own handshake offer (ADR-2057).</summary>
/// <param name="Supported">The code points of the groups offered, in order of preference.</param>
/// <param name="KeyShares">The code points of those a key share is sent for.</param>
public sealed record OfferedTlsGroups(IReadOnlyList<ushort> Supported, IReadOnlyList<ushort> KeyShares);
