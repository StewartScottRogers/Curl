using Curl.Conformance.UnitProgram.Transport;

namespace Curl.Conformance.UnitProgram;

public sealed partial class UnitPrograms
{
    /// <summary>The ported unit programs of the Transport area (BL-6282): MQTT sends, the multi handle's timer, the resolve override and the TLS shutdown; its port task appends here and nowhere else.</summary>
    private static IUnitProgram[] TransportPrograms =>
    [
        new Unit1693MqttPartialSends(),
        new Unit3230MultiTimer(),
        new Unit3271ResolveOverride(),
        new Unit4782TlsShutdownRetries(),
    ];
}
