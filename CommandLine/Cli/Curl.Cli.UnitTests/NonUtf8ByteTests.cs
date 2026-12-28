using Curl.Protocol.Abstractions;

namespace Curl.Cli.UnitTests;

/// <summary>Bytes that are not UTF-8, and paths with <c>..</c>, stay as the command line gave them (STD-631, STD-633).</summary>
[TestClass]
public sealed class NonUtf8ByteTests
{
    [TestMethod]
    public void EscapeBaseName_ANonUtf8Byte_IsPercentEncodedAsItself_Std631() =>
        Assert.AreEqual("a%E9b%20-._~", UploadUrl.EscapeBaseName("a\uDCE9b -._~"));

    [TestMethod]
    public void PathExistsOnDisk_APathForTheKernel_IsLookedUpThere_Std633()
    {
        string directory = Directory.CreateTempSubdirectory("curl-exists-").FullName.Replace('\\', '/');
        try
        {
            Directory.CreateDirectory($"{directory}/sub");
            File.WriteAllText($"{directory}/t", "x");
            PathAsGivenFiles files = new(true, new KernelPathCalls());

            Assert.IsTrue(CommandLineParser.PathExistsOnDisk($"{directory}/sub/../t", files));
            Assert.IsTrue(CommandLineParser.PathExistsOnDisk($"{directory}/sub/..", files));
            Assert.IsFalse(CommandLineParser.PathExistsOnDisk($"{directory}/sub/../none", files));
            Assert.IsTrue(CommandLineParser.PathExistsOnDisk($"{directory}/t", files));
            Assert.AreEqual(
                File.GetLastWriteTimeUtc($"{directory}/t"),
                DiskDataFileReader.ReadLastWriteTimeUtcByStat($"{directory}/sub/../t", _ => null, files));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
