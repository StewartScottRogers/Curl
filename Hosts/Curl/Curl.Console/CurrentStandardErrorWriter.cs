using System.Text;

namespace Curl.Console;

/// <summary>
/// The <see cref="TextWriter" /> over the runner's standard error as it stands at each write, so what goes
/// through it follows <c>--stderr</c>: the diagnostic log without <c>--log-file</c> (ADR-0222, decision 4) and
/// what the extension hooks tell the user (<c>TransferHookServices.StandardError</c>, ADR-1635, BL-7340).
/// It takes no lock itself: <see cref="GatedDiagnosticLog" /> holds the run's write gate around each of the
/// log's lines. Text is written as UTF-8 and flushed after every write.
/// </summary>
/// <param name="currentStandardError">Gets the stream standard error goes to now.</param>
internal sealed class CurrentStandardErrorWriter(Func<Stream> currentStandardError) : TextWriter
{
    /// <inheritdoc />
    /// <returns>UTF-8 without a byte order mark.</returns>
    public override Encoding Encoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <inheritdoc />
    public override void Write(char value) => Write(value.ToString());

    /// <inheritdoc />
    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

    /// <summary>
    /// Writes <paramref name="value" /> to standard error as UTF-8, in one write.
    /// </summary>
    /// <param name="value">The text; <see langword="null" /> writes nothing.</param>
    public override void Write(string? value)
    {
        Stream standardError = currentStandardError();
        standardError.Write(Encoding.GetBytes(value ?? string.Empty));
        standardError.Flush();
    }

    /// <summary>
    /// Flushes standard error.
    /// </summary>
    public override void Flush() => currentStandardError().Flush();
}
