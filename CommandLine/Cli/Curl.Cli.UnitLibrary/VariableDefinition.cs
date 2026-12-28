using System.Text;

namespace Curl.Cli;

/// <summary>
/// Reads a <c>--variable</c> value as curl 8.21.0's <c>setvariable</c> does and sets the variable on
/// <see cref="CommandLineOptions"/>: <c>name=content</c>, <c>name@file</c> or <c>name@-</c> (standard input),
/// optionally with a <c>[start-end]</c> or <c>[start-]</c> byte range after the name, and <c>%name</c> to
/// import the environment variable <c>name</c>, which must be set unless <c>=</c> or <c>@</c> gives a
/// default; an imported value is cut to the byte range, as curl 8.24.0 does, and a range on
/// <c>name@-</c> reads standard input only as far as its end, so the next <c>@-</c> carries on from there. A name that is empty or 128 bytes or longer,
/// and a value that is neither of these forms, are skipped with a warning; a malformed or backwards range
/// is refused, and so is a file that cannot be opened.
/// </summary>
/// <remarks>
/// Measured with the local curl 8.21.0 on 2026-09-27 (through <c>--expand-data</c> against a loopback
/// server, from PowerShell, since Git Bash rewrites some arguments) and checked against <c>src/var.c</c>
/// at tag <c>curl-8_21_0</c>. The environment is the one <see cref="CommandLineOptions.ReadEnvironmentVariable"/>
/// reads: this process's, unless the parse was given the run's own reader (BL-1943); see ADR-0064. Typed
/// <c>=content</c> is held as the bytes the argument goes out as (<see cref="CommandLineOptions.CommandLineTextBytes"/>)
/// and an imported value as UTF-8, on every platform (BL-3848, ADR-1542);
/// a file's bytes are held unchanged.
/// </remarks>
internal static class VariableDefinition
{
    private const char ImportMarker = '%';

    private const string StandardInputName = "-";

    /// <summary>Reports whether <paramref name="name"/> holds only ASCII letters, digits and underscores, as a variable name must.</summary>
    /// <param name="name">The candidate name.</param>
    /// <returns><see langword="true"/> when every character is allowed in a name.</returns>
    internal static bool IsName(string name) => NameLength(name, 0) == name.Length;

    /// <summary>Applies a <c>--variable</c> value.</summary>
    /// <param name="options">The options being filled in.</param>
    /// <param name="value">The value as given.</param>
    /// <param name="spelledOption">The option as typed, for a refusal.</param>
    /// <param name="pathExists">The parse's path-existence check, used to word a file that cannot be opened.</param>
    /// <param name="dataFileReader">Reads the file, or standard input, the value names.</param>
    /// <returns><see langword="null"/> when the value was applied or skipped; otherwise the refusal.</returns>
    internal static CommandLineRefusal? Apply(CommandLineOptions options, string value, string spelledOption, Func<string, bool> pathExists, IDataFileReader dataFileReader)
    {
        bool imports = value.StartsWith(ImportMarker);
        if (!TryReadName(options, value, imports ? 1 : 0, out string name, out string rest))
        {
            return null;
        }

        string? imported = imports ? options.ReadEnvironmentVariable(name) : null;
        return ApplyAfterName(options, name, rest, (imports, imported), (value, spelledOption, pathExists, dataFileReader));
    }

    /// <summary>
    /// Reads the byte range after the name, then refuses an import that is not set and has no default
    /// after the range, sets the variable to the imported environment value cut to the range when there is
    /// one, or else to what follows the range.
    /// </summary>
    private static CommandLineRefusal? ApplyAfterName(CommandLineOptions options, string name, string rest, (bool Imports, string? Imported) import, (string Value, string SpelledOption, Func<string, bool> PathExists, IDataFileReader DataFileReader) source)
    {
        if (!VariableByteRange.TryRead(ref rest, out VariableByteRange range))
        {
            return CommandLineRefusal.VariableSyntaxError(source.SpelledOption);
        }

        if (import.Imports && import.Imported is null && rest.Length == 0)
        {
            return CommandLineRefusal.VariableExpansionFailure(source.SpelledOption, $"Variable '{name}' import fail, not set", options.ErrorsHidden);
        }

        return import.Imported is not null
            ? Set(options, name, range.Cut(InvalidUtf8ByteEscape.Encoding.GetBytes(import.Imported)))
            : ApplyContent(options, name, rest, range, source);
    }

    /// <summary>
    /// Reads the name starting at <paramref name="nameStart"/>, or warns, as curl does, that its length
    /// (zero, or 128 bytes and more) makes it skip the variable.
    /// </summary>
    private static bool TryReadName(CommandLineOptions options, string value, int nameStart, out string name, out string rest)
    {
        int nameLength = NameLength(value, nameStart);
        name = value.Substring(nameStart, nameLength);
        rest = value[(nameStart + nameLength)..];
        if (nameLength == 0 || nameLength >= VariableExpansion.MaximumNameLength)
        {
            options.AddWarningLinesUnlessSilent(WrappedMessage.Lines("Warning: ", $"Bad variable name length ({nameLength}), skipping"));
            return false;
        }

        return true;
    }

    /// <summary>Sets the variable from what follows its name and range: <c>@file</c>, <c>@-</c> or <c>=content</c>; skips it with a warning otherwise.</summary>
    private static CommandLineRefusal? ApplyContent(CommandLineOptions options, string name, string rest, VariableByteRange range, (string Value, string SpelledOption, Func<string, bool> PathExists, IDataFileReader DataFileReader) source)
    {
        if (rest.StartsWith('@'))
        {
            return ReadFile(options, name, rest[1..], range, source.SpelledOption, source.PathExists, source.DataFileReader);
        }

        if (rest.StartsWith('='))
        {
            return Set(options, name, range.Cut(options.CommandLineTextBytes(rest[1..])));
        }

        options.AddWarningLinesUnlessSilent(WrappedMessage.Lines("Warning: ", $"Bad --variable syntax, skipping: {source.Value}"));
        return null;
    }

    private static CommandLineRefusal? ReadFile(CommandLineOptions options, string name, string file, VariableByteRange range, string spelledOption, Func<string, bool> pathExists, IDataFileReader dataFileReader)
    {
        if (file == StandardInputName)
        {
            return ReadStandardInput(options, name, range, spelledOption, dataFileReader);
        }

        return dataFileReader.TryReadFile(file, out byte[] contents)
            ? Set(options, name, range.Cut(contents))
            : RefuseUnreadableFile(options, spelledOption, file, pathExists, dataFileReader);
    }

    /// <summary>
    /// A directory or file curl's Linux and macOS builds open but cannot read is refused without a <c>Failed to open</c>
    /// line, as curl 8.24.0 refuses <c>--variable v@dir</c> (BL-6909); any other unreadable file prints it.
    /// </summary>
    private static CommandLineRefusal RefuseUnreadableFile(CommandLineOptions options, string spelledOption, string file, Func<string, bool> pathExists, IDataFileReader dataFileReader) =>
        dataFileReader.OpensButCannotBeRead(file)
            ? CommandLineRefusal.DataFileOpenedButUnreadable(spelledOption)
            : CommandLineRefusal.VariableFileUnreadable(spelledOption, file, OpenFailureReason(file, pathExists), options.ErrorsHidden);

    /// <summary>
    /// Sets a <c>--variable name@-</c> from standard input, read in text mode by curl's Windows build
    /// (<see cref="WindowsTextModeInput"/>, CGR-112); a closed standard input is refused with
    /// <see cref="CommandLineRefusal.StandardInputUnreadable"/>, as curl 8.22.0 refuses it (CGR-110).
    /// </summary>
    private static CommandLineRefusal? ReadStandardInput(CommandLineOptions options, string name, VariableByteRange range, string spelledOption, IDataFileReader dataFileReader)
    {
        byte[] contents;
        try
        {
            contents = range.End == long.MaxValue ? dataFileReader.ReadStandardInput() : dataFileReader.ReadStandardInputUpTo(range.End + 1);
        }
        catch (IOException)
        {
            return CommandLineRefusal.StandardInputUnreadable(spelledOption);
        }

        return Set(options, name, range.Cut(WindowsTextModeInput.Contents(contents, options.ActsAsWindowsSchannelBuild)));
    }

    /// <summary>
    /// The <c>strerror</c> text the Windows curl 8.21.0 prints after <c>Failed to open &lt;file&gt;: </c>,
    /// measured 2026-09-27: <c>Invalid argument</c> for the empty name, <c>Permission denied</c> for a path
    /// that exists but cannot be read (a directory), and <c>No such file or directory</c> otherwise.
    /// </summary>
    private static string OpenFailureReason(string file, Func<string, bool> pathExists)
    {
        if (file.Length == 0)
        {
            return "Invalid argument";
        }

        return pathExists(file) ? "Permission denied" : "No such file or directory";
    }

    private static CommandLineRefusal? Set(CommandLineOptions options, string name, byte[] content)
    {
        options.SetVariable(name, content);
        return null;
    }

    /// <summary>Counts the name characters (ASCII letters, digits, underscores) in <paramref name="text"/> from <paramref name="start"/>.</summary>
    private static int NameLength(string text, int start)
    {
        int end = start;
        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
        {
            end++;
        }

        return end - start;
    }
}
