using Curl.Extended.Protocol.Syslog.Url;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Client;

/// <summary>
/// Gives a <c>syslog://</c> transfer to the syslog handler as a <see cref="SyslogContext" /> carrying the transport
/// <c>--syslog-transport</c> named. Every other transfer passes through unchanged.
/// </summary>
/// <param name="transport">The transport's name.</param>
internal sealed class SyslogTransferHook(string transport) : ITransferHook
{
    /// <inheritdoc />
    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) =>
        next(string.Equals(context.Url.Scheme, SyslogUrl.Scheme, StringComparison.OrdinalIgnoreCase) ? new SyslogContext(context, transport) : context);
}
