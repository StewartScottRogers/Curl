using Curl.Cli;

namespace Curl.Engine;

/// <summary>
/// Parses a command line as a curl built with NTLM reads it (<see cref="CommandLineOptions.ActsAsNtlmBuild"/>, ADR-1641), so
/// tests of what <c>--ntlm</c>, <c>--proxy-ntlm</c> and <c>--anyauth</c> map to still reach the NTLM code curl 8.24.0 dropped.
/// </summary>
internal static class NtlmBuildCommandLine
{
    private static readonly DefaultConfigFileSearch noDefaultConfigFile = new(_ => null, isWindows: false, null, null);

    /// <summary>Parses <paramref name="arguments"/> as <see cref="CommandLineParser"/> does for a test, but as the NTLM build, with every path existing.</summary>
    /// <param name="arguments">The command line.</param>
    /// <returns>The parse result.</returns>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments) =>
        CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), DiskDataFileReader.ForProcess, noDefaultConfigFile, isWindows: false, _ => null, actsAsQuicBuild: false, actsAsEchBuild: false, actsAsCAresBuild: false, actsAsNtlmBuild: true);
}
