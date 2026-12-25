namespace Curl.Cli;

/// <summary>
/// Parses a command line as a curl built with NTLM reads it (<see cref="CommandLineOptions.ActsAsNtlmBuild"/>,
/// ADR-1641), otherwise as the Linux and macOS OpenSSL build reads it, on every platform, so tests of
/// <c>--ntlm</c>, <c>--proxy-ntlm</c> and <c>--no-proxy-ntlm</c>, which curl 8.24.0 refuses, still reach what they set.
/// </summary>
internal static class NtlmBuildParser
{
    private static readonly DefaultConfigFileSearch noDefaultConfigFile = new(_ => null, isWindows: false, null, null);

    /// <summary>Parses <paramref name="arguments"/> as <see cref="CommandLineParser.Parse(IReadOnlyList{string})"/> does, but as the NTLM build.</summary>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments) =>
        Parse(arguments, Path.Exists, new EmptyPasswordPrompt(), DiskDataFileReader.ForProcess);

    /// <summary>Parses <paramref name="arguments"/> as the four-argument <see cref="CommandLineParser"/> overload does, but as the NTLM build.</summary>
    public static CommandLineParseResult Parse(IReadOnlyList<string> arguments, Func<string, bool> pathExists, IPasswordPrompt passwordPrompt, IDataFileReader dataFileReader) =>
        CommandLineParser.Parse(arguments, pathExists, passwordPrompt, dataFileReader, noDefaultConfigFile, isWindows: false, _ => null, actsAsQuicBuild: false, actsAsEchBuild: false, actsAsCAresBuild: false, actsAsNtlmBuild: true);
}
