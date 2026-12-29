using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Cli;

/// <summary>
/// Pins BL-6795: <c>--data-urlencode</c> refuses a file longer than 2147483647 bytes as curl 8.24.0 does
/// (<c>too much data to URL encode</c>, exit 2), with a stand-in length so no such file is ever made.
/// </summary>
[TestClass]
public sealed class DataUrlEncodeSizeLimitTests
{
    private const string Url = "http://127.0.0.1/a";
    private const long OneByteOverTheLimit = int.MaxValue + 1L;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("x@big")]
    [DataRow("@big")]
    public void Parse_FileOverTheLimit_IsRefusedAsBadlyUsedWithExit2(string value)
    {
        Diagnostics.Arrange("argument", $"--data-urlencode {value}, file length {OneByteOverTheLimit}");
        CommandLineParseResult result = Parse(["--data-urlencode", value, Url], _ => OneByteOverTheLimit);

        Diagnostics.Assert("exit code", CurlExitCode.FailedInit, result.Refusal?.ExitCode);
        Assert.AreEqual(CurlExitCode.FailedInit, result.Refusal!.ExitCode);
        CollectionAssert.AreEqual(
            new[]
            {
                "curl: too much data to URL encode",
                "curl: option --data-urlencode: is badly used here",
                "curl: try 'curl --help' or 'curl --manual' for more information",
            },
            result.Refusal.StandardErrorLines.ToArray());
    }

    [TestMethod]
    public void Parse_FileOverTheLimitWithSilent_HidesTheFirstLine()
    {
        CommandLineParseResult result = Parse(["-s", "--data-urlencode", "x@big", Url], _ => OneByteOverTheLimit);

        Diagnostics.Assert("exit code", CurlExitCode.FailedInit, result.Refusal?.ExitCode);
        Assert.AreEqual(CurlExitCode.FailedInit, result.Refusal?.ExitCode);
        CollectionAssert.AreEqual(
            new[]
            {
                "curl: option --data-urlencode: is badly used here",
                "curl: try 'curl --help' or 'curl --manual' for more information",
            },
            result.Refusal!.StandardErrorLines.ToArray());
    }

    [TestMethod]
    public void Parse_FileExactlyAtTheLimit_IsReadAndEncoded()
    {
        CommandLineParseResult result = Parse(["--data-urlencode", "x@big", Url], _ => int.MaxValue);

        Diagnostics.Assert("refusal", "none", result.Refusal?.ExitCode);
        Assert.IsNull(result.Refusal);
    }

    [TestMethod]
    public void IsLongerThanIntMaxValue_LengthLookupFails_IsFalse()
    {
        DiskDataFileReader reader = new(_ => [], () => Stream.Null, _ => default, false, _ => throw new FileNotFoundException());

        bool longer = reader.IsLongerThanIntMaxValue("missing");

        Diagnostics.Assert("longer", false, longer);
        Assert.IsFalse(longer);
    }

    [TestMethod]
    public void IsLongerThanIntMaxValue_OnTheDisk_IsFalseForASmallFileAndForAMissingFile()
    {
        string file = Path.GetTempFileName();
        try
        {
            DiskDataFileReader reader = DiskDataFileReader.ForPlatform(false);

            bool smallFile = reader.IsLongerThanIntMaxValue(file);
            bool missingFile = reader.IsLongerThanIntMaxValue(file + ".missing");

            Diagnostics.Assert("small file longer", false, smallFile);
            Assert.IsFalse(smallFile);
            Assert.IsFalse(missingFile);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void IsLongerThanIntMaxValue_StandInReaderWithoutLengths_IsFalse()
    {
        IDataFileReader reader = new RecordingDataFileReader();

        bool longer = reader.IsLongerThanIntMaxValue("anything");

        Diagnostics.Assert("longer", false, longer);
        Assert.IsFalse(longer);
    }

    [TestMethod]
    public void WithStandardInput_KeepsTheFileLengthReader()
    {
        DiskDataFileReader reader = new DiskDataFileReader(_ => [], () => Stream.Null, _ => default, false, _ => OneByteOverTheLimit)
            .WithStandardInput(() => Stream.Null);

        bool longer = reader.IsLongerThanIntMaxValue("big");

        Diagnostics.Assert("longer", true, longer);
        Assert.IsTrue(longer);
    }

    [TestMethod]
    public void TooMuchDataToUrlEncode_NullOption_ThrowsArgumentNull()
    {
        ArgumentNullException exception = Assert.ThrowsExactly<ArgumentNullException>(
            () => CommandLineRefusal.TooMuchDataToUrlEncode(null!, false));

        Diagnostics.Assert("parameter", "spelledOption", exception.ParamName);
        Assert.AreEqual("spelledOption", exception.ParamName);
    }

    private static CommandLineParseResult Parse(string[] arguments, Func<string, long> fileLength) =>
        CommandLineParser.Parse(
            arguments,
            _ => true,
            new EmptyPasswordPrompt(),
            new DiskDataFileReader(_ => [0x61], () => Stream.Null, _ => default, false, fileLength),
            false);
}
