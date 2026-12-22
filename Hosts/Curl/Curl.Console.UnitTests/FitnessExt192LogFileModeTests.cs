using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>--log-file</c> is created owner-only, 0600 before the umask (ADR-1595, EXT-192, BL-6675).
/// </summary>
[TestClass]
public sealed class FitnessExt192LogFileModeTests
{
    private readonly InMemoryFileSystem files = new();

    [TestMethod]
    public async Task OpenAsync_LogFile_AsksForTheFileToBeCreatedOwnerReadWriteOnly()
    {
        await using RunDiagnosticLog log = await RunDiagnosticLog.OpenAsync(
            DiagnosticLogLevel.Verbose, "d.log", files, () => new MemoryStream(), TimeProvider.System, "\n", new WriteGate());

        Assert.AreEqual(1, files.CreateModes.Count);
        Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, files.CreateModes[0]);
    }

    [TestMethod]
    public async Task OpenAsync_LogFile_RestrictsTheOpenedFileToItsOwner_Ext221()
    {
        List<Stream> restricted = [];

        await using RunDiagnosticLog log = await RunDiagnosticLog.OpenAsync(
            DiagnosticLogLevel.Verbose, "d.log", files, () => new MemoryStream(), TimeProvider.System, "\n", new WriteGate(), restricted.Add);

        Assert.AreEqual(1, restricted.Count);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task OpenAsync_LogFileOnDisk_HasMode600UnderUmask022()
    {
        string dir = Path.Combine(Path.GetTempPath(), "curl-bl6675-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "d.log");
            await using (await RunDiagnosticLog.OpenAsync(
                DiagnosticLogLevel.Verbose, path, new Curl.Core.FileSystem.PhysicalFileSystem(), () => new MemoryStream(), TimeProvider.System, "\n", new WriteGate()))
            {
            }

            Assert.AreEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
