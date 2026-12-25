using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>The <c>nats://</c> and <c>natss://</c> extension's description and handler factory (ADR-1065).</summary>
public static class NatsExtension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "nats",
        "Talks to NATS servers (port 4222; natss:// is TLS: it starts TLS after a standard server's plain INFO line, or at once when the server stays silent for 2 seconds, as one set to handshake_first does): without -d subscribes to the URL path's subject and writes each message's payload and a newline until the server closes or ?count=N messages arrived; with -d publishes the data; with ?request publishes it with a reply subject and writes the one reply (a request nobody is subscribed to fails at once with exit 56, no responders, and one answered with a status of 400 or above, such as a JetStream pull that finds no message, exit 56 naming the status). -u gives a user and password, or a token as `-u token:` (the trailing colon stops the password prompt). With --ssl-reqd, nats:// starts TLS after the server's INFO when that offers it, and otherwise ends with exit 64 before CONNECT.",
        ["nats", "natss"],
        [],
        new Uri("https://docs.nats.io/reference/reference-protocols/nats-protocol"));

    /// <summary>Creates the handler over curl's connector, with random reply subjects.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new NatsProtocolHandler(services.Connector, NatsProtocolHandler.NewInbox, services.TlsProvider);
    }
}
