namespace Curl.Protocol.Abstractions;

/// <summary>Pins the name readers of <see cref="CurlDateParser"/> that libcurl's <c>checkday</c>, <c>checkmonth</c> and <c>checktz</c> answer, with the rows of upstream's unit4781.</summary>
[TestClass]
public sealed class CurlDateParserNameTests
{
    [TestMethod]
    [DataRow("mon", 0)]
    [DataRow("SUN", 6)]
    [DataRow("monday", 0)]
    [DataRow("thursdAY", 3)]
    [DataRow("wedmesday", -1)]
    [DataRow("monda", -1)]
    [DataRow(" monday", -1)]
    [DataRow("monday ", -1)]
    [DataRow("mo", -1)]
    [DataRow("mom", -1)]
    [DataRow("", -1)]
    public void WeekdayNumber_Name_IsTheDayOrMinusOne(string name, int expected) =>
        Assert.AreEqual(expected, CurlDateParser.WeekdayNumber(name));

    [TestMethod]
    [DataRow("jan", 0)]
    [DataRow("DEC", 11)]
    [DataRow("Sep", 8)]
    [DataRow("january", -1)]
    [DataRow("janu", -1)]
    [DataRow("monday", -1)]
    [DataRow("", -1)]
    public void MonthNumber_Name_IsTheMonthOrMinusOne(string name, int expected) =>
        Assert.AreEqual(expected, CurlDateParser.MonthNumber(name));

    [TestMethod]
    [DataRow("GMT", 0)]
    [DataRow("EST", 18000)]
    [DataRow("CEST", -7200)]
    [DataRow("A", -3600)]
    [DataRow("N", 3600)]
    [DataRow("WAST", -25200)]
    [DataRow("J", -1)]
    [DataRow("z", -1)]
    [DataRow("gmt", -1)]
    [DataRow("ZST", -1)]
    [DataRow("", -1)]
    public void ZoneNameSecondsBehindUtc_Name_IsTheOffsetOrMinusOne(string name, int expected) =>
        Assert.AreEqual(expected, CurlDateParser.ZoneNameSecondsBehindUtc(name));

    [TestMethod]
    public void NameReaders_Null_Throw()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlDateParser.WeekdayNumber(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlDateParser.MonthNumber(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlDateParser.ZoneNameSecondsBehindUtc(null!));
    }
}
