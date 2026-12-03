using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// Port of curl 8.23.0's <c>tests/unit/unit4781.c</c>: its weekday, month and zone name tables run through
/// <see cref="CurlDateParser.WeekdayNumber"/>, <see cref="CurlDateParser.MonthNumber"/> and
/// <see cref="CurlDateParser.ZoneNameSecondsBehindUtc"/>, the <c>checkday</c>, <c>checkmonth</c> and <c>checktz</c>
/// counterparts. A row whose answer differs is written to standard error, and the program answers
/// <c>CURLE_BAD_FUNCTION_ARGUMENT</c> (43), as the C program returns it, when any did.
/// </summary>
public sealed class Unit4781DateNames : IUnitProgram
{
    /// <summary>The value the C program returns when a row fails, <c>CURLE_BAD_FUNCTION_ARGUMENT</c>.</summary>
    public const int BadFunctionArgument = 43;

    private static readonly (string Name, int Expected)[] Days =
    [
        ("wedmesday", -1), ("monray", -1), ("mon", 0), ("tue", 1), ("wed", 2), ("thu", 3), ("fri", 4), ("sat", 5), ("sun", 6),
        ("monday", 0), ("tuesday", 1), ("wednesday", 2), ("thursday", 3), ("friday", 4), ("saturday", 5), ("sunday", 6),
        ("monDAY", 0), ("tueSDAY", 1), ("wedneSDAY", 2), ("thursdAY", 3), ("frIDAY", 4), ("satURDAY", 5), ("suNDAY", 6),
        ("monda", -1), ("tuesda", -1), ("wednesda", -1), ("thursda", -1), ("frida", -1), ("saturda", -1), ("sunda", -1),
        ("MON", 0), ("TUE", 1), ("WED", 2), ("THU", 3), ("FRI", 4), ("SAT", 5), ("SUN", 6),
        ("mo", -1), ("tu", -1), ("we", -1), ("th", -1), ("fr", -1), ("sa", -1), ("su", -1),
        ("mom", -1), ("tuf", -1), ("wef", -1), ("thv", -1), ("frj", -1), ("sau", -1), ("sum", -1), ("abc", -1),
        (" monday", -1), (" tuesday", -1), (" wednesday", -1), (" thursday", -1), (" friday", -1), (" saturday", -1), (" sunday", -1),
        ("monday ", -1), ("tuesday ", -1), ("wednesday ", -1), ("thursday ", -1), ("friday ", -1), ("saturday ", -1), ("sunday ", -1),
    ];

    private static readonly (string Name, int Expected)[] Months =
    [
        ("monday", -1), ("tuesday", -1), ("wednesday", -1), ("thursday", -1), ("friday", -1), ("saturday", -1),
        ("jan", 0), ("feb", 1), ("mar", 2), ("apr", 3), ("may", 4), ("jun", 5), ("jul", 6), ("aug", 7), ("sep", 8), ("oct", 9), ("nov", 10), ("dec", 11),
        ("january", -1), ("february", -1), ("march", -1), ("april", -1), ("june", -1), ("july", -1), ("august", -1), ("september", -1),
        ("october", -1), ("november", -1), ("december", -1),
        ("janu", -1), ("febr", -1), ("marc", -1), ("apri", -1), ("june", -1), ("july", -1), ("augu", -1), ("sept", -1), ("octo", -1), ("nove", -1), ("dece", -1),
        ("JAN", 0), ("FEB", 1), ("MAR", 2), ("APR", 3), ("MAY", 4), ("JUN", 5), ("JUL", 6), ("AUG", 7), ("SEP", 8), ("OCT", 9), ("NOV", 10), ("DEC", 11),
    ];

    private static readonly (string Name, int Expected)[] Zones =
    [
        ("A", -3600), ("B", -7200), ("a", -1), ("b", -1), ("C", -10800), ("D", -14400), ("E", -18000), ("F", -21600), ("G", -25200),
        ("H", -28800), ("I", -32400), ("J", -1), ("K", -36000), ("L", -39600), ("M", -43200), ("N", 3600), ("O", 7200), ("P", 10800),
        ("Q", 14400), ("R", 18000), ("S", 21600), ("T", 25200), ("U", 28800), ("V", 32400), ("X", 39600), ("Y", 43200), ("Z", 0),
        ("z", -1), ("@", -1),
        ("NT", 39600), ("UT", 0), ("nt", -1), ("ut", -1), ("PT", -1), ("CT", -1),
        ("ADT", 10800), ("AST", 14400), ("BST", -3600), ("CAT", 36000), ("CCT", -28800), ("CDT", 18000), ("CET", -3600), ("CST", 21600),
        ("EDT", 14400), ("EET", -7200), ("EST", 18000), ("FST", -7200), ("FWT", -3600), ("GMT", 0), ("GST", -36000), ("HDT", 32400),
        ("HST", 36000), ("JST", -32400), ("MDT", 21600), ("MET", -3600), ("MST", 25200), ("NZT", -43200), ("PDT", 25200), ("PST", 28800),
        ("UTC", 0), ("WAT", 3600), ("WET", 0), ("YDT", 28800), ("YST", 32400), ("yST", -1), ("ZST", -1),
        ("AHST", 36000), ("BHST", -1), ("ahst", -1), ("CEST", -7200), ("cest", -1), ("EADT", -39600), ("EAST", -36000), ("IDLE", -43200),
        ("IDLW", 43200), ("MEST", -7200), ("MESZ", -7200), ("MEWT", -3600), ("NZDT", -46800), ("NZST", -43200), ("WADT", -28800), ("WAST", -25200),
    ];

    /// <inheritdoc/>
    public string ProgramName => "unit4781";

    /// <inheritdoc/>
    public Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        int errors = CountWrongRows(context.StandardError, "Day", Days, CurlDateParser.WeekdayNumber)
            + CountWrongRows(context.StandardError, "Month", Months, CurlDateParser.MonthNumber)
            + CountWrongRows(context.StandardError, "TZ", Zones, CurlDateParser.ZoneNameSecondsBehindUtc);
        return Task.FromResult(ResultOf(errors));
    }

    /// <summary>The program's result for <paramref name="errors"/> wrong rows.</summary>
    /// <param name="errors">How many rows answered wrong.</param>
    /// <returns>Success for none, else <see cref="BadFunctionArgument"/>.</returns>
    public static UnitProgramResult ResultOf(int errors) => new(errors == 0 ? 0 : BadFunctionArgument);

    /// <summary>Checks each row of a table and writes a line for each wrong answer.</summary>
    /// <param name="standardError">Where a wrong row's line is written.</param>
    /// <param name="label">The table's label in the line, <c>Day</c>, <c>Month</c> or <c>TZ</c>.</param>
    /// <param name="rows">The names and the answers expected.</param>
    /// <param name="read">The reader that answers for a name.</param>
    /// <returns>How many rows answered wrong.</returns>
    public static int CountWrongRows(TextWriter standardError, string label, IReadOnlyList<(string Name, int Expected)> rows, Func<string, int> read)
    {
        ArgumentNullException.ThrowIfNull(standardError);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(read);
        int errors = 0;
        foreach ((string name, int expected) in rows)
        {
            int answer = read(name);
            if (answer != expected)
            {
                standardError.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{label}: {name} returned {answer}, expected {expected}"));
                errors++;
            }
        }

        return errors;
    }
}
