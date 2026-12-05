using System.Globalization;

namespace Curl.Conformance.LibTest;

/// <summary>
/// The command line of <c>cli_ev_download.c</c> (curl 8.23.0), read as <c>first.c</c>'s <c>cgetopt</c> reads it with the
/// option string <c>hn:C:t:m:</c>: options in front of the URL, a value either rest of the word (<c>-n5</c>) or the next
/// word, <c>--</c> ending the options, and exactly one URL after them.
/// </summary>
public sealed class CliEvDownloadArguments
{
    private const string Usage =
        "usage: [options] url\n" +
        "  event-based downloads with connection reuse forbidden\n" +
        "  -n number      of transfers to do serially (default: 5)\n" +
        "  -C certfile    for CA verification\n" +
        "  -t ms          server response timeout (default: libcurl default)\n" +
        "  -m ms          test time limit per transfer (default: 30000)\n";

    private static readonly Failure InvalidOption = new("invalid option", 1);

    private static readonly Failure InvalidTimeout = new("invalid timeout", 1);

    private static readonly Failure Help = new(null, 2);

    /// <summary><c>-n</c>: how many transfers to do, one after another.</summary>
    public long TransferCount { get; private set; } = 5;

    /// <summary><c>-C</c>: the file <c>CURLOPT_CAINFO</c> gets, or <see langword="null"/> for none.</summary>
    public string? CertificateFile { get; private set; }

    /// <summary><c>-t</c>: the server response timeout in milliseconds, 0 for libcurl's own.</summary>
    public long ResponseTimeoutMilliseconds { get; private set; }

    /// <summary><c>-m</c>: the time limit of one transfer in milliseconds.</summary>
    public long TestTimeoutMilliseconds { get; private set; } = 30000;

    /// <summary>The URL every transfer downloads.</summary>
    public string Url { get; private set; } = "";

    /// <summary>Reads the words after the program's name.</summary>
    /// <param name="arguments">The words.</param>
    /// <param name="standardError">Where the message and the usage go when the words are refused.</param>
    /// <param name="exitCode">The program's exit code when the words are refused: 1 for a bad option or timeout, 2 for <c>-h</c> or a wrong number of URLs.</param>
    /// <returns>The settings, or <see langword="null"/> when the words are refused.</returns>
    public static CliEvDownloadArguments? Parse(IReadOnlyList<string> arguments, TextWriter standardError, out int exitCode)
    {
        CliEvDownloadArguments parsed = new();
        Failure? failure = parsed.ReadOptions(arguments, out int index) ?? parsed.ReadUrl(arguments, index);
        exitCode = failure?.ExitCode ?? 0;
        if (failure is null)
        {
            return parsed;
        }

        if (failure.Message is not null)
        {
            standardError.Write(failure.Message + "\n");
        }

        standardError.Write(Usage);
        return null;
    }

    private Failure? ReadOptions(IReadOnlyList<string> arguments, out int index)
    {
        index = 0;
        while (index < arguments.Count && IsOptionWord(arguments[index]))
        {
            if (ReadWord(arguments, ref index) is { } failure)
            {
                return failure;
            }
        }

        index += index < arguments.Count && arguments[index] == "--" ? 1 : 0;
        return null;
    }

    // One word of options: -h, or an option that takes a value, which is the rest of the word or the next word. A lone
    // dash is skipped (upstream's cgetopt reads past its end, so the harness has nothing to match).
    private Failure? ReadWord(IReadOnlyList<string> arguments, ref int index)
    {
        string word = arguments[index++];
        if (word.Length == 1)
        {
            return null;
        }

        string? value = word.Length > 2 ? word[2..] : TakeNext(arguments, ref index);
        return word[1] == 'h' ? Help
            : "nCtm".Contains(word[1]) && value is not null ? Apply(word[1], value)
            : InvalidOption;
    }

    private static bool IsOptionWord(string word) => word != "--" && word.StartsWith('-');

    private static string? TakeNext(IReadOnlyList<string> arguments, ref int index) => index < arguments.Count ? arguments[index++] : null;

    private Failure? Apply(char option, string value)
    {
        if (option == 'C')
        {
            CertificateFile = value;
            return null;
        }

        bool isNumber = TryReadNumber(value, out long number);
        return option == 'n' ? SetTransferCount(isNumber, number) : isNumber ? SetTimeout(option, number) : InvalidTimeout;
    }

    // A -n that is no number leaves the count as it was.
    private Failure? SetTransferCount(bool isNumber, long number)
    {
        TransferCount = isNumber ? number : TransferCount;
        return null;
    }

    private Failure? SetTimeout(char option, long number)
    {
        ResponseTimeoutMilliseconds = option == 't' ? number : ResponseTimeoutMilliseconds;
        TestTimeoutMilliseconds = option == 'm' ? number : TestTimeoutMilliseconds;
        return null;
    }

    private Failure? ReadUrl(IReadOnlyList<string> arguments, int index)
    {
        if (arguments.Count - index != 1)
        {
            return new Failure("not enough arguments", 2);
        }

        Url = arguments[index];
        return null;
    }

    // curlx_str_number: the leading digits, up to LONG_MAX; no digits or too many is a failure.
    private static bool TryReadNumber(string value, out long number)
    {
        int length = value.TakeWhile(char.IsAsciiDigit).Count();
        number = 0;
        return length > 0 && long.TryParse(value.AsSpan(0, length), NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }

    private sealed record Failure(string? Message, int ExitCode);
}
