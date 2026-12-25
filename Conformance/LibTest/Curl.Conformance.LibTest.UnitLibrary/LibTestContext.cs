using Curl.Api.EngineContracts;

namespace Curl.Conformance.LibTest;

/// <summary>
/// What libtest's <c>first.c</c> hands a program's <c>test()</c>: the command-line arguments
/// after the program name, the case's test number (<c>testnum</c>) and its URL
/// (<c>argv[1]</c>, <c>URL</c>).
/// </summary>
public sealed class LibTestContext
{
    /// <summary>Creates the context for one run of a program.</summary>
    /// <param name="testNumber">The upstream case's number, such as 500; never negative.</param>
    /// <param name="arguments">
    /// The arguments after the program name, as the case's <c>&lt;command&gt;</c> line gives them;
    /// the first is the URL, and none (a case with no <c>&lt;command&gt;</c>, test501) leaves <see cref="Url"/> <see langword="null"/>. Copied, so a list changed afterwards leaves the context as created.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/> or one of them is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="testNumber"/> is negative.</exception>
    public LibTestContext(int testNumber, IReadOnlyList<string> arguments)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(testNumber);
        ArgumentNullException.ThrowIfNull(arguments);
        string[] copy = [.. arguments];
        if (Array.IndexOf(copy, null) >= 0)
        {
            throw new ArgumentNullException(nameof(arguments), "A libtest argument cannot be null.");
        }

        TestNumber = testNumber;
        Arguments = copy;
    }

    /// <summary>
    /// The engine the program's <c>curl_global_init</c> takes, reaching the case's servers, or
    /// <see langword="null"/> when none was given, so the program's init fails. The program owns it:
    /// its <c>curl_global_cleanup</c> disposes it.
    /// </summary>
    public ICurlEngine? Engine { get; init; }

    /// <summary>
    /// The table the program's <c>socketpair()</c> calls make pairs in; the harness gives the same table to
    /// <see cref="Engine"/> as its supplied sockets, so a pair's libcurl end the open-socket callback returns becomes
    /// the transfer's connection (BL-6866). A table of its own by default, which no engine reads.
    /// </summary>
    public LibTestSocketPairs SocketPairs { get; init; } = new();

    /// <summary>The program's <c>stdout</c>, which the case runner compares with <c>&lt;verify&gt;&lt;stdout&gt;</c>; nothing by default.</summary>
    public Stream StandardOutput { get; init; } = Stream.Null;

    /// <summary>The program's <c>stderr</c>, where a failing step writes its line; nothing by default.</summary>
    public TextWriter StandardError { get; init; } = TextWriter.Null;

    /// <summary>The upstream case's number, libtest's <c>testnum</c>.</summary>
    public int TestNumber { get; }

    /// <summary>The arguments after the program name; <c>Arguments[0]</c>, when given, is <see cref="Url"/>.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>
    /// The case's URL, libtest's <c>URL</c> (<c>argv[1]</c>), or <see langword="null"/> when no argument was
    /// given, as <c>first.c</c> leaves <c>URL</c> NULL for a case with no <c>&lt;command&gt;</c> (test501, test509).
    /// </summary>
    public string? Url => ArgumentOrNull(0);

    /// <summary>The second argument, libtest's <c>libtest_arg2</c>, or <see langword="null"/> when not given.</summary>
    public string? Argument2 => ArgumentOrNull(1);

    /// <summary>The third argument, libtest's <c>libtest_arg3</c>, or <see langword="null"/> when not given.</summary>
    public string? Argument3 => ArgumentOrNull(2);

    /// <summary>The fourth argument, libtest's <c>libtest_arg4</c>, or <see langword="null"/> when not given.</summary>
    public string? Argument4 => ArgumentOrNull(3);

    private string? ArgumentOrNull(int index) => index < Arguments.Count ? Arguments[index] : null;
}
