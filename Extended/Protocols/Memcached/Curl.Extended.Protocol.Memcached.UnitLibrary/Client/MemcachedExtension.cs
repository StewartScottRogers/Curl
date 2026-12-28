using Curl.Extension.Abstractions.Description;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

/// <summary>The <c>memcached://</c> and <c>memcacheds://</c> extension's description and handler factory (ADR-1999, ADR-2000).</summary>
public static class MemcachedExtension
{
    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "memcached",
        "Sends one memcached command over the text protocol for each memcached://host[:port]/ URL, port 11211, or memcacheds:// over TLS on the same port: the path is /get/<key>, /gat/<key>?exptime=, /set/<key>, /add/<key>, /replace/<key>, /append/<key>, /prepend/<key>, /delete/<key>, /incr/<key>/<number>, /decr/<key>/<number>, /touch/<key>?exptime=, /flush_all, /version or /stats. set, add, replace, append and prepend store the data of -d or -T; set, add and replace take ?flags= and ?exptime=. A value is written exactly as stored; any other reply as lines. A missing key is exit 78, an item not stored exit 25, a malformed URL exit 3, data missing or not wanted exit 2, a server error exit 8. Several URLs for one server share one connection. -u name:password, or the same in the URL, logs in only where the server answers version with CLIENT_ERROR unauthenticated; a refused login is exit 67.",
        ["memcached", "memcacheds"],
        [],
        new Uri("https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt"));

    /// <summary>Creates the handler over curl's connector.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new MemcachedProtocolHandler(services.Connector);
    }
}
