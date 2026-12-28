using Curl.Extended.Protocol.Memcached.Login;
using Curl.Extended.Protocol.Memcached.Url;
using Curl.Extended.Protocol.Memcached.Wire;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

/// <summary>
/// Serves <c>memcached://host[:port]/command/...</c> and, over TLS, <c>memcacheds://</c>, port 11211: one command for each URL, its reply written to the
/// output (ADR-1999, ADR-2000). Everything a URL or its data can get wrong is refused before connecting.
/// </summary>
/// <param name="connector">Opens the connection to the server, or gives a kept one.</param>
internal sealed class MemcachedProtocolHandler(IConnector connector) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile;

    /// <summary>The port connected to when the URL names none.</summary>
    internal const int DefaultPort = 11211;

    private const string Scheme = "memcached";

    private const string SecureScheme = "memcacheds";

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = [Scheme, SecureScheme];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (SslRequiredRefusal.RefusalOf(context, SecureScheme) is { } refusal)
        {
            return refusal;
        }

        MemcachedUrlCommand? command = MemcachedUrlCommand.Parse(context.Url.AbsolutePath, context.Url.Query);
        if (command is null)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, "No memcached command found in the URL");
        }

        return RefusalOf(context, command) ?? await RunAsync(context, command).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives where to connect: the URL's host and its port or 11211, with TLS for <c>memcacheds</c>, kept for the next URL
    /// to the same server with the same user name, since a login belongs to its connection.
    /// </summary>
    internal static ConnectTarget TargetOf(ITransferContext context)
    {
        CurlUrl url = context.Url;
        bool useTls = string.Equals(url.Scheme, SecureScheme, StringComparison.OrdinalIgnoreCase);
        string pool = useTls ? SecureScheme : Scheme;
        return new ConnectTarget(url.IdnHost, url.Port >= 0 ? url.Port : DefaultPort, useTls)
        {
            PoolScheme = context.Credentials is { } credentials ? $"{pool} {credentials.UserName}" : pool,
            Proxy = context.Proxy,
            Events = context.Events,
            DiagnosticLog = context.DiagnosticLog,
        };
    }

    /// <summary>Gives the refusal of credentials, or of data given or missing for the command; <see langword="null" /> when there is none.</summary>
    private static TransferResult? RefusalOf(ITransferContext context, MemcachedUrlCommand command)
    {
        if (context.Credentials is { } credentials && !MemcachedLogin.CanSend(credentials))
        {
            return TransferResult.Failure(CurlExitCode.LoginDenied, "A memcached user name or password is empty or holds a space or a control character");
        }

        if (command.Shape.TakesData == MemcachedRequestData.IsGiven(context))
        {
            return null;
        }

        // Data given to a command that takes none is a refused option (exit 4, ADR-2006); missing data is not.
        (CurlExitCode exitCode, string needs) = command.Shape.TakesData ? (CurlExitCode.FailedInit, "needs") : (CurlExitCode.NotBuiltIn, "takes no");
        return TransferResult.Failure(exitCode, $"The memcached command {command.Shape.Name} {needs} data from -d or -T");
    }

    private async ValueTask<TransferResult> RunAsync(ITransferContext context, MemcachedUrlCommand command)
    {
        if (await MemcachedRequestData.ReadAsync(context).ConfigureAwait(false) is not { } data)
        {
            return TransferResult.Failure(CurlExitCode.SendError, "The data for memcached is larger than 64 MiB");
        }

        byte[] request = MemcachedRequestEncoding.Encode(command, data);
        return await WholeResultTransfer.RunAsync(context, output => ExchangeAsync(context, command, request, data.Length, output)).ConfigureAwait(false);
    }

    private async ValueTask<TransferResult> ExchangeAsync(ITransferContext context, MemcachedUrlCommand command, byte[] request, long dataLength, Stream output)
    {
        ConnectResult connect = await connector.ConnectAsync(TargetOf(context), context.CancellationToken).ConfigureAwait(false);
        if (connect.Connection is not { } connection)
        {
            return new TransferResult(connect.ExitCode, 0, connect.ErrorMessage) { IsConnectionRefused = connect.IsConnectionRefused };
        }

        context.Progress.ReportTransferStarted();
        await using (connection.ConfigureAwait(false))
        {
            return await new MemcachedExchange(connection, context.CancellationToken)
                .RunAsync(command, request, dataLength, output, context.Progress, connect.IsReused ? null : context.Credentials).ConfigureAwait(false);
        }
    }
}
