using System.Globalization;

namespace Curl.Console;

/// <summary>
/// Names the files <c>--no-clobber</c> tries once the one asked for is taken, as curl 8.23.0's
/// <c>tool_cb_wrt.c</c> does: the number goes before the last extension of the file's own name
/// (<c>a.txt</c> gives <c>a-1.txt</c>, <c>x.tar.gz</c> gives <c>x.tar-1.gz</c>), and a name with no
/// extension, or whose only dot is its first character or its last (<c>a.</c> gives <c>a..1</c>), gets <c>.N</c> after it
/// (<c>noext.1</c>, <c>.hidden.1</c>). A dot in a directory part is never an extension.
/// Measured 2026-12-02 with the 8.23.0 Schannel build (BL-6192).
/// </summary>
internal static class NoClobberFileName
{
    /// <summary>The highest number tried: curl 8.23.0's <c>next_num &lt; MAX_CLOBBER_ATTEMPTS</c> (9999) loop tries <c>1</c> to <c>9998</c>.</summary>
    internal const int LastNumber = 9998;

    /// <summary>Puts <paramref name="number" /> into <paramref name="path" /> the way <c>--no-clobber</c> does.</summary>
    /// <param name="path">The name that is already taken.</param>
    /// <param name="number">The number to put in, from 1 to <see cref="LastNumber" />.</param>
    /// <returns>The numbered name.</returns>
    internal static string Numbered(string path, int number)
    {
        ArgumentNullException.ThrowIfNull(path);
        string digits = number.ToString(CultureInfo.InvariantCulture);
        int nameStart = path.AsSpan().LastIndexOfAny('/', '\\') + 1;
        int dot = path.LastIndexOf('.');
        return dot > nameStart && dot + 1 < path.Length
            ? string.Concat(path.AsSpan(0, dot), "-", digits, path.AsSpan(dot))
            : path + "." + digits;
    }
}
