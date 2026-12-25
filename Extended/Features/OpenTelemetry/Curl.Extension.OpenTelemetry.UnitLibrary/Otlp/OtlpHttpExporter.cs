using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.OpenTelemetry.Otlp;

/// <summary>
/// Sends an OTLP/HTTP export request (OTLP specification 1.5.0, "OTLP/HTTP"): one <c>POST</c> of the JSON body to the
/// traces endpoint, used as given, over a connection curl's <see cref="IConnector" /> opens, with TLS for <c>https</c>
/// that verifies the collector's certificate even when the transfer was given <c>-k</c> (EXT-191), and through the
/// proxy curl's options choose for the collector's own URL unless the no-proxy list exempts it (EXT-202, ADR-1621,
/// EXT-220, ADR-1662).
/// A 2xx status is success ("Full Success"); any other answer, or none, is a failure, reported and never retried.
/// The rest of the answer is read before the connection is closed, and nothing in it changes the outcome (BL-6740).
/// </summary>
/// <param name="connector">Opens the connection to the collector.</param>
internal sealed class OtlpHttpExporter(IConnector connector)
{
    private const int MaxStatusLineLength = 8192;

    /// <summary>How long the collector may take to send the rest of its answer after the status line.</summary>
    private static readonly TimeSpan AnswerRemainderTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets what chooses the proxy for the collector's own URL (<see cref="TransferHookServices.EndpointProxySelectorFor" />:
    /// <c>-x</c>, else the proxy variable of the endpoint's scheme, ADR-1662), which the export goes through unless
    /// <see cref="NoProxy" /> exempts the collector's host; by default none, to connect directly.
    /// </summary>
    internal EndpointProxySelector SelectProxy { get; init; } = EndpointProxySelection.Always(null);

    /// <summary>Gets the transfer's no-proxy list (<see cref="ITransferContext.NoProxy" />), or <see langword="null" /> to exempt no host.</summary>
    internal string? NoProxy { get; init; }

    /// <summary>Gets the clock that bounds the read of the rest of the collector's answer; the system's by default.</summary>
    internal TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Posts <paramref name="body" /> to <paramref name="endpoint" />.</summary>
    /// <param name="endpoint">The traces endpoint, such as <c>http://localhost:4318/v1/traces</c>.</param>
    /// <param name="body">The JSON <c>ExportTraceServiceRequest</c>.</param>
    /// <param name="cancellationToken">Cancels the export.</param>
    /// <returns><see langword="null" /> when the collector accepted the spans; otherwise why the export failed.</returns>
    internal async Task<string?> ExportAsync(string endpoint, byte[] body, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return $"the endpoint \"{endpoint}\" is not an http or https URL";
        }

        // The collector's trust never follows the transfer's -k, as curl keeps --doh-insecure and --proxy-insecure apart
        // from it (EXT-191, ADR-1601); the export goes through the proxy chosen for its own URL (EXT-202, EXT-220, ADR-1621, ADR-1662).
        if (!SelectProxy(uri, out var proxy, out var unusableProxy))
        {
            return $"could not choose a proxy for {uri.IdnHost}: {unusableProxy.ErrorMessage}";
        }

        var route = ProxiedEndpointRoute.For(uri, proxy, NoProxy);
        var connect = await connector.ConnectAsync(route.Target, cancellationToken);
        if (connect.Connection is not { } connection)
        {
            return $"could not connect to {uri.IdnHost}: {connect.ErrorMessage}";
        }

        await using (connection)
        {
            return await PostAsync(connection, RequestBytes(uri, route, body), cancellationToken);
        }
    }

    private async Task<string?> PostAsync(IConnection connection, byte[] request, CancellationToken cancellationToken)
    {
        try
        {
            await connection.WriteAsync(request, cancellationToken);
            await connection.FlushAsync(cancellationToken);
            return await ReadOutcomeAsync(connection, cancellationToken);
        }
        catch (IOException failure)
        {
            return failure.Message;
        }
    }

    private async Task<string?> ReadOutcomeAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var statusLine = await ReadStatusLineAsync(connection, cancellationToken);
        if (StatusOf(statusLine) is not { } status)
        {
            return "the collector sent no HTTP response";
        }

        if (statusLine.EndsWith('\n'))
        {
            await ReadAnswerRemainderAsync(connection, status, cancellationToken);
        }

        return status is >= 200 and < 300 ? null : $"the collector answered {statusLine.TrimEnd('\r', '\n')}";
    }
    private static byte[] RequestBytes(Uri endpoint, ProxiedEndpointRoute route, byte[] body)
    {
        var host = endpoint.HostNameType == UriHostNameType.IPv6 ? $"[{endpoint.IdnHost}]" : endpoint.IdnHost;
        var head = new StringBuilder()
            .Append("POST ").Append(route.RequestTarget).Append(" HTTP/1.1\r\n")
            .Append("Host: ").Append(endpoint.IsDefaultPort ? host : $"{host}:{endpoint.Port}").Append("\r\n");
        if (route.ProxyAuthorization is { } proxyAuthorization)
        {
            head.Append("Proxy-Authorization: ").Append(proxyAuthorization).Append("\r\n");
        }

        head.Append("Content-Type: ").Append(OtlpJsonWriter.ContentType).Append("\r\n")
            .Append("Content-Length: ").Append(body.Length).Append("\r\n")
            .Append("Connection: close\r\n\r\n");
        return [.. Encoding.Latin1.GetBytes(head.ToString()), .. body];
    }

    // The line keeps its line feed, which a line cut short by the limit or the close does not have.
    private static async Task<string> ReadStatusLineAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var line = new List<byte>();
        var buffer = new byte[1];
        while (line.Count < MaxStatusLineLength && buffer[0] != '\n' && await connection.ReadAsync(buffer, cancellationToken) == 1)
        {
            line.Add(buffer[0]);
        }

        return Encoding.Latin1.GetString([.. line]);
    }

    // The status has already said whether the collector took the spans, so a rest that fails, stalls or is cancelled changes nothing.
    private async Task ReadAnswerRemainderAsync(IConnection connection, int status, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(AnswerRemainderTimeout, TimeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            await new OtlpCollectorAnswerRemainder(connection).ReadAsync(status, either.Token);
        }
        catch (Exception failure) when (failure is IOException or OperationCanceledException)
        {
        }
    }

    private static int? StatusOf(string statusLine)
    {
        var parts = statusLine.TrimEnd('\r', '\n').Split(' ', 3);
        return parts.Length >= 2 && parts[0].StartsWith("HTTP/", StringComparison.Ordinal)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var status)
            ? status
            : null;
    }
}
