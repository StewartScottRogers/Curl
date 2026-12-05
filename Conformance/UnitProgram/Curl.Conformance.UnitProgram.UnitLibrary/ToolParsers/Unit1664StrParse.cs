using System.Globalization;

namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// Port of curl 8.23.0's <c>tests/unit/unit1664.c</c>: every table of its string-parsing checks run through
/// <see cref="CurlxStrParse"/>, each row written to standard output as the C program's <c>curl_mprintf</c>
/// writes it, which is all the case checks. Like the C program it counts no failure.
/// </summary>
public sealed class Unit1664StrParse : IUnitProgram
{
    private static readonly string[] WordInputs = ["word", "word ", " word ", "wo rd", "word(", "wor(d", "perfect", "", "longerth"];

    private static readonly string[] QuotedInputs =
    [
        "\"word\"", "\"word", "word\"", "\"word\"\"", "\"word\" ", " \"word\"", "\"perfect\"", "\"p r e t\"", "\"perfec\\\"",
        "\"trail\\\"\"", "\"trail2\\\"\"", "\"trail33\\\"\"", "\"0\\\\\\\\\\\\\"", "\"1\\\\\\\\\\\\\\\"", "\"\"", string.Empty, "\"longerth\"",
    ];

    private static readonly string[] SingleInputs = ["a", "aa", "A", "b", "\\", " ", string.Empty];

    private static readonly string[] SingleSpaceInputs = ["a", "aa", "A", "b", "\\", " ", "\t", "\n", string.Empty];

    private static readonly string[] NumberInputs =
        ["1", "10000", "1234", "1235", "1236", "01234", "00000000000000000000000000001234", "0123 345", "0123O345", "-12", " 123", string.Empty];

    private static readonly string[] HexAndOctalInputs =
        ["1", "1000", "1234", "1235", "1236", "01234", "00000000000000000000000000001234", "0123 345", "0123O345", "-12", " 123", string.Empty];

    private static readonly (string Text, long Max)[] DecimalMaximums =
    [
        ("00", 8), ("1", 8), ("1", 1), ("2", 1), ("2", 2), ("5", 6), ("000000000000000000000006", 6), ("7", 6), ("8", 6), ("9", 8),
        ("10", 10), ("11", 10), ("12", 10),
    ];

    private static readonly (string Text, long Max)[] HexMaximums =
    [
        ("00", 8), ("1", 8), ("1", 1), ("2", 1), ("2", 2), ("5", 6), ("000000000000000000000006", 6), ("7", 6), ("8", 6), ("9", 8),
        ("a", 14), ("b", 14), ("c", 14), ("d", 14), ("e", 14), ("f", 14), ("f", 15), ("10", 16), ("11", 16), ("12", 16),
    ];

    private static readonly (string Text, long Max)[] OctalMaximums =
    [
        ("00", 4), ("1", 4), ("1", 4), ("2", 4), ("3", 4), ("4", 4), ("5", 4), ("000000000000000000000006", 6), ("7", 7), ("10", 8),
        ("11", 8), ("11", 9), ("12", 9), ("13", 9), ("8", 10),
    ];

    private static readonly string[] LargeDecimals =
    [
        "9223372036854775807", "9223372036854775808", "18446744073709551615", "18446744073709551616", "18446744073709551617",
        "0123456799a", "0123456789", "123498760b", "1234987607611298232", "1111111111111111111", "2222222222222222222",
        "00000000000000000000000000000009223372036854775807", "3333333333333333333", "4444444444444444444", "5555555555555555555",
        "6666666666666666666", "7777777777777777777", "8888888888888888888", "999999999999999999",
    ];

    private static readonly string[] NewlineInputs = ["a", "aa", "A", "b", "\\", " ", "\n", "\r", "\r\n", "\f", string.Empty];

    private static readonly string[] LargeOctals =
    [
        "777777777777777777777", "1000000000000000000000", "111111111111111111111", "222222222222222222222", "333333333333333333333",
        "444444444444444444444", "555555555555555555555", "666666666666666666666",
    ];

    private static readonly string[] LargeHexes =
    [
        "7FFFFFFFFFFFFFFF", "8000000000000000", "1111111111111111", "2222222222222222", "3333333333333333", "4444444444444444",
        "5555555555555555", "6666666666666666", "7777777777777777", "888888888888888", "999999999999999", "aaaaaaaaAAAAAAA",
        "bbbbbbbbBBBBBBB", "BBBBBBBBbbbbbbb", "ccccccccCCCCCCC", "ddddddddDDDDDDD", "eeeeeeeeEEEEEEE", "ffffffffFFFFFFF", "abcdef", "ABCDEF",
    ];

    private static readonly WordReader ReadWord = ReadWordOfSeven;

    private static readonly WordReader ReadUntil = ReadUntilDOfSeven;

    private static readonly WordReader ReadQuotedWord = ReadQuotedWordOfSeven;

    private static readonly ByteReader ReadSingle = ReadSingleA;

    private static readonly ByteReader ReadSingleSpace = CurlxStrParse.SingleSpace;

    private static readonly NumberReader ReadNumber = CurlxStrParse.Number;

    private static readonly NumberReader ReadHex = CurlxStrParse.Hex;

    private static readonly NumberReader ReadOctal = CurlxStrParse.Octal;

    private delegate int WordReader(string line, ref int position, out string word);

    private delegate int ByteReader(string line, ref int position);

    private delegate int NumberReader(string line, ref int position, long max, out long number);

    /// <inheritdoc/>
    public string ProgramName => "unit1664";

    /// <summary>The lines the C program writes, in order.</summary>
    /// <returns>Each line without its line feed.</returns>
    public static IReadOnlyList<string> Lines()
    {
        List<string> lines = [];
        AddWordLines(lines, "curlx_str_word", WordInputs, ReadWord);
        AddWordLines(lines, "curlx_str_until", WordInputs, ReadUntil);
        AddWordLines(lines, "curlx_str_quotedword", QuotedInputs, ReadQuotedWord);
        AddByteLines(lines, "curlx_str_single", SingleInputs, ReadSingle);
        AddByteLines(lines, "curlx_str_singlespace", SingleSpaceInputs, ReadSingleSpace);
        AddNumberLines(lines, "curlx_str_number", NumberInputs, 1235, ReadNumber);
        AddMaximumLines(lines, "curlx_str_number varying max", DecimalMaximums, ReadNumber);
        AddMaximumLines(lines, "curlx_str_hex varying max", HexMaximums, ReadHex);
        AddMaximumLines(lines, "curlx_str_octal varying max", OctalMaximums, ReadOctal);
        AddNumberLines(lines, "curlx_str_number / max", LargeDecimals, long.MaxValue, ReadNumber);
        AddNewlineLines(lines);
        AddNumberLines(lines, "curlx_str_hex", HexAndOctalInputs, 0x1235, ReadHex);
        AddNumberLines(lines, "curlx_str_octal", HexAndOctalInputs, 669, ReadOctal);
        AddNumberLines(lines, "curlx_str_octal / max", LargeOctals, long.MaxValue, ReadOctal);
        AddNumberLines(lines, "curlx_str_hex / max", LargeHexes, long.MaxValue, ReadHex);
        return lines;
    }

    /// <inheritdoc/>
    public async Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        StandardOutputLines output = new(context);
        foreach (string line in Lines())
        {
            await output.WriteLineAsync(line, cancellationToken).ConfigureAwait(false);
        }

        return UnitProgramResult.Success;
    }

    private static int ReadWordOfSeven(string line, ref int position, out string word) => CurlxStrParse.Word(line, ref position, 7, out word);

    private static int ReadUntilDOfSeven(string line, ref int position, out string word) => CurlxStrParse.Until(line, ref position, 7, 'd', out word);

    private static int ReadQuotedWordOfSeven(string line, ref int position, out string word) => CurlxStrParse.QuotedWord(line, ref position, 7, out word);

    private static int ReadSingleA(string line, ref int position) => CurlxStrParse.Single(line, ref position, 'a');

    private static string Int(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static void AddWordLines(List<string> lines, string title, string[] inputs, WordReader read)
    {
        lines.Add(title);
        for (int index = 0; index < inputs.Length; index++)
        {
            int position = 0;
            int result = read(inputs[index], ref position, out string word);
            lines.Add($"{index}: (\"{inputs[index]}\") {result}, \"{word}\" [{word.Length}], line {position}");
        }
    }

    private static void AddByteLines(List<string> lines, string title, string[] inputs, ByteReader read)
    {
        lines.Add(title);
        for (int index = 0; index < inputs.Length; index++)
        {
            int position = 0;
            int result = read(inputs[index], ref position);
            lines.Add($"{index}: (\"{inputs[index]}\") {result}, line {position}");
        }
    }

    private static void AddNumberLines(List<string> lines, string title, string[] inputs, long max, NumberReader read)
    {
        lines.Add(title);
        for (int index = 0; index < inputs.Length; index++)
        {
            int position = 0;
            int result = read(inputs[index], ref position, max, out long number);
            lines.Add($"{index}: (\"{inputs[index]}\") {result}, [{Int(number)}] line {position}");
        }
    }

    private static void AddMaximumLines(List<string> lines, string title, (string Text, long Max)[] rows, NumberReader read)
    {
        lines.Add(title);
        for (int index = 0; index < rows.Length; index++)
        {
            int position = 0;
            int result = read(rows[index].Text, ref position, rows[index].Max, out long number);
            lines.Add($"{index}: (\"{rows[index].Text}\") max {Int(rows[index].Max)} == {result}, [{Int(number)}]");
        }
    }

    private static void AddNewlineLines(List<string> lines)
    {
        lines.Add("curlx_str_newline");
        for (int index = 0; index < NewlineInputs.Length; index++)
        {
            int position = 0;
            int result = CurlxStrParse.NewlineByte(NewlineInputs[index], ref position);
            int first = NewlineInputs[index].Length == 0 ? 0 : NewlineInputs[index][0];
            lines.Add($"{index}: (%{first:x2}) {result}, line {position}");
        }
    }
}
