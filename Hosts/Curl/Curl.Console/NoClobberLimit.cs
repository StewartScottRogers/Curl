using System.Globalization;

namespace Curl.Console;

/// <summary>
/// The highest number <c>--no-clobber</c> tries: <see cref="NoClobberFileName.LastNumber" />, or, in curl's debug
/// build, one below the whole number in <c>CURL_MAX_CLOBBER</c> (curl's <c>next_num &lt; max_num</c> loop; upstream's test1683 sets 100 so it
/// need not make 9999 files). Off by default, as in curl's release build; the conformance harness turns it on (ADR-1530).
/// </summary>
internal static class NoClobberLimit
{
    /// <summary>The variable curl's debug build reads.</summary>
    internal const string VariableName = "CURL_MAX_CLOBBER";

    /// <summary>The largest value the variable may hold, as curl's <c>curlx_str_number</c> limit of 100000.</summary>
    internal const int MaxVariableValue = 100000;

    /// <summary>Gives the highest number <c>--no-clobber</c> tries on this run.</summary>
    /// <param name="honoursVariable">Whether the debug-build variable is read.</param>
    /// <param name="readEnvironmentVariable">Reads one environment variable; <see langword="null" /> when it is not set.</param>
    /// <returns>The variable's number when it is honoured, a whole number from 1 and below <see cref="NoClobberFileName.LastNumber" />; otherwise <see cref="NoClobberFileName.LastNumber" />.</returns>
    internal static int Of(bool honoursVariable, Func<string, string?> readEnvironmentVariable)
    {
        ArgumentNullException.ThrowIfNull(readEnvironmentVariable);
        return honoursVariable
            && int.TryParse(readEnvironmentVariable(VariableName), NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            && number is >= 1 and <= MaxVariableValue
            ? Math.Max(1, number - 1)
            : NoClobberFileName.LastNumber;
    }
}
