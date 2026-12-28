using System.Text;

namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>A header output that keeps the text written to it and tells when that is a given text.</summary>
public sealed class ExpectedTextStream : MemoryStream
{
    private readonly Lock gate = new();

    private string expected = string.Empty;

    private TaskCompletionSource held = new();

    /// <summary>Gets the text written so far, as Latin-1.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Waits until <see cref="Text" /> is <paramref name="text" />.</summary>
    /// <param name="text">The text.</param>
    /// <returns>A task that completes when it is.</returns>
    public Task HoldsAsync(string text)
    {
        lock (gate)
        {
            expected = text;
            held = new(TaskCreationOptions.RunContinuationsAsynchronously);
            CompleteWhenHeld();
            return held.Task;
        }
    }

    /// <inheritdoc />
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            Text += Encoding.Latin1.GetString(buffer.Span);
            CompleteWhenHeld();
        }

        return ValueTask.CompletedTask;
    }

    private void CompleteWhenHeld()
    {
        if (Text == expected)
        {
            held.TrySetResult();
        }
    }
}
