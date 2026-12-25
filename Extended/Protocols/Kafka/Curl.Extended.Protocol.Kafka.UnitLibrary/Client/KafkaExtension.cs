using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>The <c>kafka://</c> and <c>kafkas://</c> extension's description and handler factory (ADR-1076).</summary>
public static class KafkaExtension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "kafka",
        "Produces and consumes Kafka records: kafka://host/topic[/partition] with -d produces one record whose value is the data, otherwise it consumes the partition from ?offset=N (default the oldest record the broker still holds) to its end and writes each record value and a newline; kafkas:// adds TLS. With -u it logs in with SASL PLAIN, or with SCRAM-SHA-512 or SCRAM-SHA-256 when the broker does not enable PLAIN but offers one (the strongest offered, with SCRAM-SHA-256 tried when the broker refuses the SCRAM-SHA-512 login and enables both), and a refused login ends with exit 67. With --oauth2-bearer and no -u it logs in with SASL OAUTHBEARER (RFC 7628), and a broker that does not enable it ends with exit 67.",
        ["kafka", "kafkas"],
        [],
        new Uri("https://kafka.apache.org/protocol"));

    /// <summary>Creates the handler over curl's connector.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new KafkaProtocolHandler(services.Connector);
    }
}
