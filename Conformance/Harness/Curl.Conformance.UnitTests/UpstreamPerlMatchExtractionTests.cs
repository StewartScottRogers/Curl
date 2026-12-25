namespace Curl.Conformance;

/// <summary>
/// Pins <see cref="UpstreamPerlMatchExtraction"/>: test3039's and test3040's strip line keeping only the numbers of
/// the last progress meter update, the template's escapes and capture groups, and the Perl it does not read.
/// </summary>
[TestClass]
public sealed class UpstreamPerlMatchExtractionTests
{
    private const string ProgressLine =
        @"$_ = /\r\s*(\d+|--)\s+(\d+|--)\s+(\d+)\s+(\d+)\s+\d+\s+0\s+[ 0-9.:kMGTPEdhmy>]*\r?\n$/ ? ""$1 $2 $3 $4\r\n"" : """";";

    [TestMethod]
    [DataRow("\r100   100    10     6  100     0      0      0  0:00:00 0:00:00 0:00:00     0\n", "100 100 10 6\r\n")]
    [DataRow("\r  0     0    0     0    0     0      0      0 --:--:-- --:--:-- --:--:--     0\r100   --   26     0  100     0      0      0  0:00:00 0:00:00 0:00:00     0\r\n", "100 -- 26 0\r\n")]
    [DataRow("  % Total    % Received % Xferd  Average Speed   Time    Time     Time  Current\n", "")]
    [DataRow("                                 Dload  Upload   Total   Spent    Left  Speed\n", "")]
    [DataRow("", "")]
    public void Apply_ProgressMeterLine_KeepsTheNumbersOrEmptiesTheLine(string line, string expected)
    {
        string? actual = IUpstreamPerlLineEdit.Parse(ProgressLine)?.Apply(line);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(@"$_ = /^(a)(b)?/ ? ""[$1|$2|$3]\t\\\$ cost $"" : """"", "ab", "[a|b|]\t\\$ cost $")]
    [DataRow(@"$_ = /^(a)(b)?/ ? ""[$1|$2|$3]"" : """"", "ac", "[a||]")]
    [DataRow(@"$_ = /^(a)/ ? ""$1\n"" : """"", "xa", "")]
    public void Apply_Template_ExpandsGroupsAndEscapesAsPerlDoes(string code, string line, string expected)
    {
        string? actual = IUpstreamPerlLineEdit.Parse(code)?.Apply(line);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow(@"$_ = /(/ ? ""$1"" : """";")]
    [DataRow(@"$_ = /a/ ? ""$1"" : ""b"";")]
    [DataRow("$_ = ''")]
    public void LineEditParse_OtherPerl_ReturnsNull(string code)
    {
        Assert.IsNull(IUpstreamPerlLineEdit.Parse(code));
    }
}
