using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>The <c>amqp://</c> and <c>amqps://</c> extension's description and handler factory (ADR-1091).</summary>
public static class Amqp0Extension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "amqp0",
        "Publishes or gets one message over AMQP 0-9-1 (RabbitMQ): the URL path is /<virtual host>/<queue>, the queue is declared passively first so an existing queue is used as it is, and a missing one is created durable, -d publishes the data to it through the default exchange in confirm mode (a publish the broker refuses with basic.nack ends with exit 55), without -d basic.get writes one message's body; --user or the URL's user information log in with PLAIN, amqps:// adds TLS.",
        ["amqp", "amqps"],
        [],
        new Uri("https://www.rabbitmq.com/resources/specs/amqp0-9-1.pdf"));

    /// <summary>Creates the handler over curl's connector.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new Amqp0ProtocolHandler(services.Connector);
    }
}
