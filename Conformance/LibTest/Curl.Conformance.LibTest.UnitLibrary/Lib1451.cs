using System.Runtime.CompilerServices;
using System.Text;
using Libcurl.Misc.Printf;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1451.c</c> (a unit check built as a libtest, curl 8.23.0): on Windows, the bare <c>%I</c> length modifier follows
/// the native pointer and <c>size_t</c> width, not <c>curl_off_t</c>'s - <c>%In</c> stores the count of bytes written so far
/// into a <c>size_t</c> and <c>%Iu</c> consumes a <c>size_t</c>-sized argument. Upstream compiles both checks only for
/// <c>_WIN32</c>, so on any other platform the program does nothing and succeeds. The result is the failure count
/// (<c>UNITTEST_END_SIMPLE</c>).
/// </summary>
public sealed class Lib1451 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib1451";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var check = new LibTestAssertions(context.StandardError);
        Test(check, OperatingSystem.IsWindows());
        return Task.FromResult(LibTestResult.FromCurlCode(check.FailuresAsResult));
    }

    /// <summary>The two checks, made only <paramref name="onWindows"/>.</summary>
    /// <param name="check">Counts and reports failed checks.</param>
    /// <param name="onWindows">Whether the program runs where upstream compiles the checks (<c>_WIN32</c>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="check"/> is <see langword="null"/>.</exception>
    public static void Test(LibTestAssertions check, bool onWindows)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (!onWindows)
        {
            return;
        }

        // The count is a size_t (64 bits here); upstream's guard bytes around it catch a write of the wrong width, which a box cannot overrun.
        var count = new StrongBox<long>(-1);
        byte[] output = new byte[64];
        int returned = CurlPrintf.MSNPrintf(output, "0123456789%In", count);
        _ = check.FailUnless(returned == 10, "curl_msnprintf returned unexpected length", "rc == 10");
        _ = check.FailUnless(count.Value == 10, "%In wrote the wrong count", "canary.count == 10");

        _ = CurlPrintf.MSNPrintf(output, "%Iu-%d", (nuint)0x11223344, 42);
        string text = Encoding.ASCII.GetString(output, 0, Array.IndexOf(output, (byte)0));
        _ = check.FailUnless(text == "287454020-42", "%Iu did not consume a size_t-sized argument", "!strcmp(buf, \"287454020-42\")");
    }
}
