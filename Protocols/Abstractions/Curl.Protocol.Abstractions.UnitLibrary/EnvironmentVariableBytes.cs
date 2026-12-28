using System.Runtime.InteropServices;
using System.Text;

namespace Curl.Protocol.Abstractions;

/// <summary>An environment variable's value with the bytes that are not UTF-8 kept (ADR-2007).</summary>
/// <remarks>
/// .NET reads such a byte as U+FFFD. Off Windows a value holding U+FFFD is therefore read again with
/// <c>getenv(3)</c> and decoded with <see cref="SurrogateEscapeUtf8" />.
/// </remarks>
public static partial class EnvironmentVariableBytes
{
    /// <summary>The value of the process's variable, or <see langword="null" /> when it is not set.</summary>
    /// <param name="name">The variable's name.</param>
    public static string? Read(string name) =>
        Read(name, Environment.GetEnvironmentVariable, ByteReader);

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-2007: the platform picks the branch.")]
    private static Func<string, byte[]?>? ByteReader => OperatingSystem.IsWindows() ? null : ReadWithGetenv;

    internal static string? Read(string name, Func<string, string?> readText, Func<string, byte[]?>? readBytes)
    {
        string? text = readText(name);
        return text is not null && text.Contains('\uFFFD', StringComparison.Ordinal) && readBytes?.Invoke(name) is { } bytes
            ? SurrogateEscapeUtf8.Decode(bytes)
            : text;
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-2007: a thin adapter over Linux and macOS's getenv.")]
    private static unsafe byte[]? ReadWithGetenv(string name)
    {
        fixed (byte* terminated = Encoding.UTF8.GetBytes(name + '\0'))
        {
            byte* value = GetEnvironmentValue(terminated);
            return value == null ? null : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(value).ToArray();
        }
    }

    // Bytes, so that no marshalling stub is generated.
    [LibraryImport("libc", EntryPoint = "getenv")]
    private static unsafe partial byte* GetEnvironmentValue(byte* name);
}
