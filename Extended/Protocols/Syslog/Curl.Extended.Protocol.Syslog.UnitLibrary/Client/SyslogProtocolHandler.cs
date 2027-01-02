using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Transport;
using Curl.Extended.Protocol.Syslog.Url;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Client;

/// <summary>
/// Serves <c>syslog://host[:port]/</c> and <c>syslogs://host[:port]/</c>: sends <c>-d</c>'s text as one RFC 5424 message, or one message for each line of
/// <c>-T</c>'s upload, over TLS for <c>syslogs:</c>, else the transport <c>--syslog-transport</c> names (UDP by default). Nothing is written to the
/// output, and exit 0 means sent, not received; over TLS it also means no refusal came back in the channel's wait (ADR-2006). Every refusal is made before a connection is opened.
/// </summary>
/// <param name="services">Curl's connection services.</param>
/// <param name="hostName">Gives this computer's host name, for a URL with no <c>host</c> key.</param>
internal sealed class SyslogProtocolHandler(ProtocolHandlerServices services, Func<string> hostName) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Credentials;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = [SyslogUrl.Scheme, SyslogUrl.SecureScheme];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            return await WholeResultTransfer.RunAsync(context, _ => SendAsync(context)).ConfigureAwait(false);
        }
        catch (SyslogException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message);
        }
    }

    private async ValueTask<TransferResult> SendAsync(ITransferContext context)
    {
        ISyslogTransport transport = SyslogTransportSelection.TransportFor(context.FindContext<SyslogContext>()?.Transport ?? SyslogTransportSelection.Udp, services, context);
        RefuseLogin(context);
        SyslogUrl url = SyslogUrl.Read(context.Url, hostName);
        RefuseSslRequired(context);
        SyslogTexts texts = SyslogTexts.Of(context);
        context.Progress.ReportTransferStarted();
        if (await texts.NextAsync(context.CancellationToken).ConfigureAwait(false) is { } first)
        {
            await SendMessagesAsync(transport, url, first, texts, context).ConfigureAwait(false);
        }

        return TransferResult.Success(0);
    }

    private static async ValueTask SendMessagesAsync(ISyslogTransport transport, SyslogUrl url, byte[] first, SyslogTexts rest, ITransferContext context)
    {
        SyslogMessageBuilder builder = new(url.Header, context.TimeProvider);
        ISyslogChannel channel = await transport.OpenAsync(url.Host, url.Port, context).ConfigureAwait(false);
        await using (channel.ConfigureAwait(false))
        {
            for (byte[]? text = first; text is not null; text = await rest.NextAsync(context.CancellationToken).ConfigureAwait(false))
            {
                byte[] sent = await channel.SendAsync(builder.Build(text), context.CancellationToken).ConfigureAwait(false);
                context.Events.ReportDataSent(sent);
                context.Progress.ReportUploaded(rest.BytesTaken, rest.Length);
            }

            await channel.CompleteAsync(context.CancellationToken).ConfigureAwait(false);
        }
    }

    private static void RefuseLogin(ITransferContext context)
    {
        if (context.Credentials is not null || context.Url.User is not null)
        {
            throw new SyslogException(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// has no login: give no user name or password, neither with -u nor in the URL");
        }
    }

    private static void RefuseSslRequired(ITransferContext context)
    {
        if (context.SslLevel == TransportSecurityLevel.Required && context.Url.Scheme == SyslogUrl.Scheme)
        {
            throw new SyslogException(CurlExitCode.UseSslFailed, "Requested SSL level failed: syslog:// sends in clear text; use syslogs://");
        }
    }
}
