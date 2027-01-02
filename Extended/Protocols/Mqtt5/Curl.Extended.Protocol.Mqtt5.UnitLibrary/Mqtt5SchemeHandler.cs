using Curl.Extended.Protocol.Mqtt5.Client;
using Curl.Extended.Protocol.Mqtt5.WebSocket;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Mqtt5;

/// <summary>
/// Serves all three MQTT 5 schemes as one handler, so the extension registers with one line (ADR-0999): each transfer
/// goes to a <see cref="Mqtt5WebSocketProtocolHandler"/> when its URL's scheme is <c>mqtt5+ws</c> and to a
/// <see cref="Mqtt5ProtocolHandler"/> for <c>mqtt5</c> and <c>mqtt5s</c>, made over <paramref name="connector"/> for
/// that transfer (ADR-1086).
/// </summary>
/// <param name="connector">Opens the connection to the broker.</param>
public sealed class Mqtt5SchemeHandler(IConnector connector) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <summary>Gets what the three schemes understand together; <c>mqtt5</c> and <c>mqtt5s</c> refuse <c>-H</c>, <c>-b</c> and <c>--oauth2-bearer</c> themselves (BL-7725, BL-7735).</summary>
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Header | RequestOptions.Cookie | RequestOptions.Credentials | RequestOptions.BearerToken;

    private const string WebSocketScheme = "mqtt5+ws";

    /// <summary>The schemes served: <c>mqtt5</c>, <c>mqtt5s</c> and <c>mqtt5+ws</c>.</summary>
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["mqtt5", "mqtt5s", WebSocketScheme];

    /// <summary>Hands the transfer to the handler for its URL's scheme.</summary>
    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (SslRequiredRefusal.RefusalOf(context, "mqtt5s") is { } refusal)
        {
            return ValueTask.FromResult(refusal);
        }

        if (string.Equals(context.Url.Scheme, WebSocketScheme, StringComparison.OrdinalIgnoreCase))
        {
            return new Mqtt5WebSocketProtocolHandler(connector).ExecuteAsync(context);
        }

        // Only the opening handshake of mqtt5+ws has fields for headers, cookies and a bearer token (ADR-2058).
        return UnderstoodRequestOptionRefusal.RefusalOf(context, UnderstoodRequestOptions & ~(RequestOptions.Header | RequestOptions.Cookie | RequestOptions.BearerToken)) is { } fieldRefusal
            ? ValueTask.FromResult(fieldRefusal)
            : new Mqtt5ProtocolHandler(connector).ExecuteAsync(context);
    }
}
