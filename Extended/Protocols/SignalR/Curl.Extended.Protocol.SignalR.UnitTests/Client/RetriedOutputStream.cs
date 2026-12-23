using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>Keeps across a retry what Curl's <c>-o</c> file keeps: the bytes declared unrepeatable (ADR-1692).</summary>
internal sealed class RetriedOutputStream : MemoryStream
{
    private long declaredLength;

    /// <summary>Gets the stream's text.</summary>
    public string Text => Encoding.UTF8.GetString(ToArray());

    /// <summary>Empties the stream of everything not declared unrepeatable, as <c>--retry</c> does before it repeats.</summary>
    public void CutBackForRetry() => SetLength(declaredLength);

    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        declaredLength = UnrepeatableOutput.IsDeclared ? Length : declaredLength;
        return Task.CompletedTask;
    }
}
