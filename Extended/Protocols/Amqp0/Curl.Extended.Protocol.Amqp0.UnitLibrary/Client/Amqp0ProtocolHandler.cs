using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>
/// Serves <c>amqp://</c> (port 5672) and <c>amqps://</c> (port 5671, TLS from the connector) as an AMQP 0-9-1 client
/// (ADR-1060): it declares the URL's queue in the URL's virtual host, and with a body (<c>-d</c>, or the file <c>-T</c> uploads) publishes it there,
/// otherwise takes one message with basic.get and writes its body to the output. <c>--user</c> is the PLAIN login,
/// guest/guest without it. The exchange itself is <see cref="Amqp0ClientFlow"/>.
/// </summary>
/// <param name="connector">Makes the TCP or TLS connection.</param>
public sealed class Amqp0ProtocolHandler(IConnector connector) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Credentials;

    private const string SecureScheme = "amqps";

    private const int DefaultPort = 5672;

    private const int SecureDefaultPort = 5671;

    /// <summary>The schemes served: <c>amqp</c> and <c>amqps</c>.</summary>
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["amqp", SecureScheme];

    /// <summary>Connects to the URL's host and runs the publish or get flow.</summary>
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (SslRequiredRefusal.RefusalOf(context, SecureScheme) is { } refusal)
        {
            return refusal;
        }

        try
        {
            Amqp0UrlQueue queue = Amqp0UrlQueue.Decode(context.Url);
            return await WholeResultTransfer.RunAsync(context, output => TransferAsync(context, queue, output)).ConfigureAwait(false);
        }
        catch (Amqp0ClientException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message);
        }
    }

    internal static ConnectTarget TargetOf(ITransferContext context)
    {
        CurlUrl url = context.Url;
        bool useTls = string.Equals(url.Scheme, SecureScheme, StringComparison.OrdinalIgnoreCase);
        int port = url.Port >= 0 ? url.Port : useTls ? SecureDefaultPort : DefaultPort;
        return new ConnectTarget(url.IdnHost, port, useTls)
        {
            Proxy = context.Proxy,
            Events = context.Events,
            DiagnosticLog = context.DiagnosticLog,
        };
    }

    /// <summary>The body to publish: <c>-d</c>s data, else the whole <c>-T</c> upload, else none (basic.get).</summary>
    private static async ValueTask<ReadOnlyMemory<byte>?> RequestBodyAsync(ITransferContext context)
    {
        if (context.PostData is not null || context.Upload is not { } upload)
        {
            return context.PostData;
        }

        using var body = new MemoryStream();
        await upload.CopyToAsync(body, context.CancellationToken).ConfigureAwait(false);
        return body.ToArray();
    }

    private async ValueTask<TransferResult> TransferAsync(ITransferContext context, Amqp0UrlQueue queue, Stream output)
    {
        ConnectResult connect = await connector.ConnectAsync(TargetOf(context), context.CancellationToken).ConfigureAwait(false);
        if (connect.Connection is not { } connection)
        {
            return new TransferResult(connect.ExitCode, 0, connect.ErrorMessage) { IsConnectionRefused = connect.IsConnectionRefused };
        }

        context.Progress.ReportTransferStarted();
        await using (connection.ConfigureAwait(false))
        {
            var flow = new Amqp0ClientFlow(connection, output, context.Progress, context.CancellationToken);
            try
            {
                await flow.RunAsync(queue, context.Credentials, await RequestBodyAsync(context).ConfigureAwait(false)).ConfigureAwait(false);
                return TransferResult.Success(flow.BytesWritten);
            }
            catch (Amqp0ClientException failure)
            {
                return new TransferResult(failure.ExitCode, flow.BytesWritten, failure.Message) { Report = new TransferReport { DownloadSize = flow.BytesWritten, UploadSize = flow.BodyBytesSent, UploadSizeIsFinal = true } };
            }
        }
    }
}
