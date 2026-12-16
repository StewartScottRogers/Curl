using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Curl.Conformance;

/// <summary>
/// Compares what one run of a test case produced against the case's <c>&lt;verify&gt;</c> section
/// and <c>&lt;reply&gt;</c> data, the way <c>runtests.pl</c> at <c>curl-8_21_0</c> checks a finished
/// test, and names the first difference.
/// </summary>
/// <remarks>
/// <para>
/// Checked in this order: <c>&lt;protocol&gt;</c> against the bytes the server received, with
/// <c>&lt;strip&gt;</c> lines removed from both and <c>&lt;strippart&gt;</c> run on the received
/// lines; <c>&lt;proxy&gt;</c> the same way against the bytes the http-proxy server on
/// <c>%PROXYPORT</c> received, as <c>runtests.pl</c> compares its proxy log; <c>&lt;upload&gt;</c>
/// against the uploaded message with <c>&lt;strippart&gt;</c> run on it but no <c>&lt;strip&gt;</c>; the <c>--output</c> file (a libtest program's stdout for a <c>&lt;tool&gt;</c> run) against <c>&lt;datacheck&gt;</c> (and <c>&lt;datacheck1&gt;</c> to
/// <c>&lt;datacheck9&gt;</c> after it), or <c>&lt;data&gt;</c> when there is none, unless
/// <c>&lt;data&gt;</c> says <c>nocheck</c> or both are empty and it does not say <c>sendzero</c>;
/// <c>&lt;socks&gt;</c> against what the socksd emulation logged, as written; <c>&lt;dns&gt;</c>
/// against the dnsd emulation's query lines, both sorted, the logged ones kept only where its <c>host</c> pattern matches;
/// <c>&lt;stdout&gt;</c> and <c>&lt;stderr&gt;</c> with <c>&lt;stripfile&gt;</c> run on the output,
/// stdout first losing Curl's own <c>--ai-help</c> help lines (<see cref="UpstreamCurlOnlyHelpLines"/>);
/// each <c>&lt;file&gt;</c> to <c>&lt;file4&gt;</c> against the named file with the matching
/// <c>&lt;stripfileN&gt;</c>; <c>&lt;notexists&gt;</c>; and last the exit code against
/// <c>&lt;errorcode&gt;</c>, any one of its comma-separated codes, 0 when absent.
/// </para>
/// <para>
/// A verify part whose body is the line <c>%EMPTY</c> expects no bytes at all.
/// Expected bodies have <c>nonewline</c> and <c>crlf</c> applied. Under <c>mode="text"</c> both
/// sides are normalized to CRLF, as upstream does on platforms that translate text, so the
/// comparison does not depend on the platform's line endings. Under <c>mode="warn"</c> (curl
/// 8.22.0) each line of both sides loses its first <c>Warning: </c> and carriage return and its
/// line feed becomes a space, so wrapped warnings compare as one line. A stripped line that ends up empty
/// is dropped, as upstream drops it.
/// </para>
/// </remarks>
internal static class UpstreamCaseVerification
{
    private static readonly string[] FileSuffixes = ["", "1", "2", "3", "4"];

    /// <summary>Finds the first way the run differs from what the case expects.</summary>
    /// <param name="testCase">The expanded case.</param>
    /// <param name="run">What the run produced.</param>
    /// <returns>A sentence naming the first difference, or <see langword="null"/> when the run matches.</returns>
    public static string? FindFirstDifference(UpstreamTestCase testCase, UpstreamCaseRun run) =>
        FindFirstDifference(testCase, run, UpstreamRegex.MatchTimeout);

    /// <summary>Finds the first way the run differs from what the case expects.</summary>
    /// <param name="testCase">The expanded case.</param>
    /// <param name="run">What the run produced.</param>
    /// <param name="stripMatchTimeout">How long one <c>&lt;strip&gt;</c> pattern match may run.</param>
    /// <returns>A sentence naming the first difference, or <see langword="null"/> when the run matches.</returns>
    public static string? FindFirstDifference(UpstreamTestCase testCase, UpstreamCaseRun run, TimeSpan stripMatchTimeout)
    {
        Func<string?>[] checks =
        [
            () => CompareProtocol(testCase, "protocol", run.ReceivedBytes, stripMatchTimeout),
            () => CompareProtocol(testCase, "proxy", run.ProxyReceivedBytes, stripMatchTimeout),
            () => CompareUpload(testCase, run.UploadedBytes),
            () => CompareSocks(testCase, run.SocksLog),
            () => CompareDns(testCase, run.DnsLog),
            () => CompareReplyData(testCase, run),
            () => CompareOutput(testCase, "stdout", "stripfile", UpstreamCurlOnlyHelpLines.Remove(run.StandardOutput)),
            () => CompareStandardError(testCase, run),
            .. FileSuffixes.Select<string, Func<string?>>(suffix => () => CompareFile(testCase, suffix)),
            () => CheckNotExists(testCase),
            () => CompareExitCode(testCase, run.ExitCode),
        ];
        try
        {
            return checks.Select(check => check()).FirstOrDefault(difference => difference is not null);
        }
        catch (RegexMatchTimeoutException exception)
        {
            return $"the strip pattern {exception.Pattern} took longer than {exception.MatchTimeout.TotalSeconds.ToString(CultureInfo.InvariantCulture)} seconds";
        }
    }

    private static string? CompareProtocol(UpstreamTestCase testCase, string partName, byte[] received, TimeSpan stripMatchTimeout)
    {
        if (testCase.Find("verify", partName) is not { } part)
        {
            return null;
        }

        Regex[] strips = [.. UpstreamTestPartBodies.Lines(testCase.Find("verify", "strip"))
            .Select(line => UpstreamRegex.TryCreate(line, RegexOptions.None, stripMatchTimeout)).OfType<Regex>(), .. FtpQuitStrips(testCase, stripMatchTimeout)];
        byte[] expected = Strip(Expected(part), strips, []);
        byte[] actual = Strip(received, strips, Substitutions(testCase, "strippart"));
        return UpstreamFirstDifference.Describe($"<verify><{partName}>", expected, actual);
    }

    // From curl 8.24.0 an FTP case's <protocol> no longer lists the QUIT curl sends at exit (the six that still
    // name it say <strip> QUIT): a case with an FTP server drops that line from both sides.
    private static IEnumerable<Regex> FtpQuitStrips(UpstreamTestCase testCase, TimeSpan stripMatchTimeout) =>
        UpstreamTestPartBodies.Lines(testCase.Find("client", "server")).Intersect(UpstreamCaseScreening.FtpServers).Any()
            ? [new Regex(@"^QUIT\r?$", RegexOptions.None, stripMatchTimeout)]
            : [];

    // runtests.pl runs each <strippart> line on the stored upload, as on the protocol, but no <strip>,
    // then compares it with <upload>: test646 and test1187 cut their random MIME boundary that way.
    private static string? CompareUpload(UpstreamTestCase testCase, byte[] uploaded) =>
        testCase.Find("verify", "upload") is { } part
            ? UpstreamFirstDifference.Describe("<verify><upload>", Expected(part), Strip(uploaded, [], Substitutions(testCase, "strippart")))
            : null;

    // runtests.pl compares socksd's dump file with <socks> as written, with no strip (test719 to test721).
    private static string? CompareSocks(UpstreamTestCase testCase, byte[] socksLog) =>
        testCase.Find("verify", "socks") is { } part
            ? UpstreamFirstDifference.Describe("<verify><socks>", Expected(part), socksLog)
            : null;

    // runtests.pl sorts dnsd.input's lines and <dns>'s, keeps only the logged lines its host attribute
    // matches as a Perl pattern when it has one (test2104 leaves out curl's HTTPS queries), and compares them.
    private static string? CompareDns(UpstreamTestCase testCase, string dnsLog)
    {
        if (testCase.Find("verify", "dns") is not { } part)
        {
            return null;
        }

        Regex? host = part.GetAttribute("host") is { } pattern ? UpstreamRegex.TryCreate(pattern, RegexOptions.None) : null;
        IEnumerable<string> logged = dnsLog.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => host?.IsMatch(line) ?? true);
        return UpstreamFirstDifference.Describe("<verify><dns>", SortedLines(UpstreamTestPartBodies.Lines(part)), SortedLines(logged));
    }

    private static byte[] SortedLines(IEnumerable<string> lines) =>
        Encoding.Latin1.GetBytes(string.Concat(lines.Order(StringComparer.Ordinal).Select(line => line + "\n")));

    // runtests.pl compares <reply><data> with $CURLOUT: the --output file for a curl run, and for a tool
    // run the program's stdout, which runner.pm 8.22.0 sets $CURLOUT to (test500, BL-2560).
    private static string? CompareReplyData(UpstreamTestCase testCase, UpstreamCaseRun run)
    {
        UpstreamTestSection? data = testCase.Find("reply", "data");
        byte[] expected = ExpectedReplyData(testCase, data);
        bool sendsZero = data?.IsAttributeSet("sendzero") == true;
        return data?.IsAttributeSet("nocheck") == true || expected.Length == 0 && !sendsZero
            ? null
            : UpstreamFirstDifference.Describe($"{run.ReplyDataName} against <reply><data>", Normalized(expected, data), Normalized(run.ReplyDataBytes, data));
    }

    private static byte[] ExpectedReplyData(UpstreamTestCase testCase, UpstreamTestSection? data)
    {
        UpstreamTestSection[] checks = new[] { "datacheck", "datacheck1", "datacheck2", "datacheck3", "datacheck4", "datacheck5", "datacheck6", "datacheck7", "datacheck8", "datacheck9" }
            .Select(name => testCase.Find("reply", name)).OfType<UpstreamTestSection>().ToArray();
        UpstreamTestSection[] parts = checks.Length > 0 ? checks : new[] { data }.OfType<UpstreamTestSection>().ToArray();
        return parts.SelectMany(part => UpstreamTestPartBodies.WithoutFinalNewline(UpstreamTestPartBodies.Decoded(part), part)).ToArray();
    }

    private static string? CompareOutput(UpstreamTestCase testCase, string name, string stripPartName, byte[] output) =>
        CompareOutput(testCase, name, stripPartName, output, logDirectory: null);

    // The harness's %LOGDIR is absolute and about 100 characters long where runtests.pl's is "log", so
    // curl wraps a Note: or Warning: naming it at 79 columns where upstream keeps one line. When the
    // expected stderr names %LOGDIR, both sides are compared with those wrapped lines joined (ADR-0475).
    private static string? CompareStandardError(UpstreamTestCase testCase, UpstreamCaseRun run) =>
        CompareOutput(testCase, "stderr", "stripfile", run.StandardError, run.LogDirectory);

    private static string? CompareOutput(UpstreamTestCase testCase, string name, string stripPartName, byte[] output, string? logDirectory)
    {
        if (testCase.Find("verify", name) is not { } part)
        {
            return null;
        }

        byte[] expected = UpstreamTestPartBodies.WithCrlf(UpstreamTestPartBodies.WithoutFinalNewline(Body(part), part), part);
        byte[] actual = Strip(output, [], Substitutions(testCase, stripPartName));
        if (logDirectory is not null && Encoding.Latin1.GetString(expected).Contains(logDirectory, StringComparison.Ordinal))
        {
            expected = UpstreamWrappedMessageLines.Unwrap(expected);
            actual = UpstreamWrappedMessageLines.Unwrap(actual);
        }

        return UpstreamFirstDifference.Describe($"<verify><{name}>", Normalized(expected, part), Normalized(actual, part));
    }

    private static string? CompareFile(UpstreamTestCase testCase, string suffix)
    {
        if (testCase.Find("verify", "file" + suffix) is not { } part)
        {
            return null;
        }

        string path = UpstreamUtf8Words.AsSystemText(part.GetAttribute("name")!);
        byte[] actual = File.Exists(path) ? File.ReadAllBytes(path) : [];
        return UpstreamFirstDifference.Describe(
            $"<verify><file{suffix}> ({path})",
            Normalized(Expected(part), part),
            Normalized(Strip(actual, [], Substitutions(testCase, "stripfile" + suffix)), part));
    }

    private static string? CheckNotExists(UpstreamTestCase testCase) =>
        UpstreamTestPartBodies.Lines(testCase.Find("verify", "notexists")).FirstOrDefault(Path.Exists) is { } path
            ? $"<verify><notexists>: {path} exists"
            : null;

    // runtests.pl splits <errorcode> on commas and accepts any listed code (test305's "77,60"); screening
    // has already skipped a case with an entry that is not a number.
    private static string? CompareExitCode(UpstreamTestCase testCase, int exitCode)
    {
        string text = UpstreamTestPartBodies.Text(testCase.Find("verify", "errorcode")).Trim() is { Length: > 0 } listed ? listed : "0";
        return ExpectedExitCodes(text).Contains(exitCode) ? null : $"<verify><errorcode>: expected exit code {text}, got {exitCode}";
    }

    /// <summary>The exit codes an <c>&lt;errorcode&gt;</c> lists, split on commas as <c>runtests.pl</c> does.</summary>
    /// <param name="text">The part's trimmed, non-empty text.</param>
    /// <returns>Each listed code, with <see cref="int.MinValue"/> for an entry that is not a number.</returns>
    internal static int[] ExpectedExitCodes(string text) =>
        text.Split(',', StringSplitOptions.TrimEntries).Select(entry => int.TryParse(entry, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int code) ? code : int.MinValue).ToArray();

    // nonewline before crlf, as runtests.pl chomps the last line before subnewlines: forcing CRLF
    // first would leave a carriage return the request never ends in.
    private static byte[] Expected(UpstreamTestSection part) =>
        UpstreamTestPartBodies.WithCrlf(UpstreamTestPartBodies.WithoutFinalNewline(Body(part), part), part);

    // A verify part holding only %EMPTY expects nothing (test2012 to test2014): the part has to
    // exist to be checked, and an empty one would not mark it as meant to be empty.
    // A part with a loadfile attribute expects the named file's bytes, as getpart.pm's loadfile does (test1279).
    private static byte[] Body(UpstreamTestSection part) =>
        part.GetAttribute("loadfile") is { } loadFile ? File.ReadAllBytes(UpstreamUtf8Words.AsSystemText(loadFile))
        : part.Content.Span.SequenceEqual("%EMPTY\n"u8) ? [] : part.Content.ToArray();

    private static byte[] Normalized(byte[] body, UpstreamTestSection? part) =>
        part?.GetAttribute("mode") switch
        {
            "text" => UpstreamTestSectionLineEndings.NormalizeText(body),
            "warn" => UpstreamTestSectionLineEndings.NormalizeWarnings(body),
            _ => body,
        };

    private static IUpstreamPerlLineEdit[] Substitutions(UpstreamTestCase testCase, string name) =>
        UpstreamTestPartBodies.Lines(testCase.Find("verify", name))
            .Select(IUpstreamPerlLineEdit.Parse).OfType<IUpstreamPerlLineEdit>().ToArray();

    // Removes the lines a strip pattern matches, runs each substitution on the rest, and drops
    // the lines that end up empty.
    private static byte[] Strip(byte[] body, Regex[] strips, IUpstreamPerlLineEdit[] substitutions)
    {
        StringBuilder result = new();
        foreach (string line in UpstreamTestLines.SplitAfterLineFeeds(Encoding.Latin1.GetString(body)))
        {
            if (!strips.Any(strip => strip.IsMatch(line)))
            {
                result.Append(substitutions.Aggregate(line, (text, substitution) => substitution.Apply(text)));
            }
        }

        return Encoding.Latin1.GetBytes(result.ToString());
    }
}
