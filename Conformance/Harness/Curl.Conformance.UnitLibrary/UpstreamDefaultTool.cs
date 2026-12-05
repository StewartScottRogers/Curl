using System.Globalization;
using System.Text;

namespace Curl.Conformance;

/// <summary>
/// The program a case runs in place of curl when it has no <c>&lt;client&gt;&lt;tool&gt;</c> part, as
/// <c>runtests.pl</c> chooses it from curl 8.23.0 on (<c>docs/tests/FILEFORMAT.md</c>): <c>lib&lt;n&gt;</c> for a
/// case whose keywords list <c>libtest</c>, <c>unit&lt;n&gt;</c> for <c>unittest</c> and <c>tool&lt;n&gt;</c> for
/// <c>tunittest</c>, where <c>&lt;n&gt;</c> is the test number.
/// </summary>
public static class UpstreamDefaultTool
{
    private static readonly (string Keyword, string Prefix)[] KeywordPrefixes =
        [("libtest", "lib"), ("unittest", "unit"), ("tunittest", "tool")];

    /// <summary>
    /// The case with the default <c>&lt;client&gt;&lt;tool&gt;</c> part its keywords name added, or the case itself
    /// when it already has a <c>&lt;tool&gt;</c> or its keywords name none.
    /// </summary>
    /// <param name="testCase">The parsed, expanded case.</param>
    /// <param name="testNumber">The case's number.</param>
    /// <returns>The case runtests.pl runs.</returns>
    public static UpstreamTestCase WithDefaultTool(UpstreamTestCase testCase, int testNumber)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        if (testCase.Find("client", "tool") is not null)
        {
            return testCase;
        }

        IReadOnlyList<string> keywords = UpstreamTestPartBodies.Lines(testCase.Find("info", "keywords"));
        string? prefix = KeywordPrefixes.FirstOrDefault(pair => keywords.Contains(pair.Keyword, StringComparer.Ordinal)).Prefix;
        if (prefix is null)
        {
            return testCase;
        }

        byte[] content = Encoding.ASCII.GetBytes($"{prefix}{testNumber.ToString(CultureInfo.InvariantCulture)}\n");
        UpstreamTestSection tool = new("client", "tool", new Dictionary<string, string>(StringComparer.Ordinal), content, 0);
        return new UpstreamTestCase([.. testCase.Sections, tool]);
    }
}
