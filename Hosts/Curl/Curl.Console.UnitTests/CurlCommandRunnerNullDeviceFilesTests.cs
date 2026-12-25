using Curl.Engine;

namespace Curl.Console;

/// <summary>
/// Pins STD-561 (BL-7045): <c>--create-dirs</c> makes no folder for, or under, a name that is the
/// Windows null device, as curl 8.24.0 does (measured 2026-12-23).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerNullDeviceFilesTests
{
    private readonly PhysicalOutputPaths windowsOutputPaths = new(isRegularFile: null, CRuntimeErrorNumbers.Windows, findsDosDevices: true);

    [TestMethod]
    public void CreateLeadingDirectories_NullDeviceInAnExistingFolder_MakesNoFolder()
    {
        string folder = Directory.CreateTempSubdirectory("curl-null-device-").FullName;

        DirectoryCreationFailure? failure = OutputFileDirectories.CreateLeadingDirectories(windowsOutputPaths, folder + "/a/NUL/y", runsOnWindows: true);

        Assert.IsNull(failure);
        CollectionAssert.AreEqual(new[] { Path.Combine(folder, "a") }, Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories));
        Directory.Delete(folder, recursive: true);
    }

    [TestMethod]
    public void CreateLeadingDirectories_WherePlatformHasNoDevices_MakesTheFolder()
    {
        string folder = Directory.CreateTempSubdirectory("curl-null-device-").FullName;
        PhysicalOutputPaths outputPaths = new(isRegularFile: null, CRuntimeErrorNumbers.Linux);

        DirectoryCreationFailure? failure = OutputFileDirectories.CreateLeadingDirectories(outputPaths, folder + "/plain/y", runsOnWindows: false);

        Assert.IsNull(failure);
        Assert.IsTrue(Directory.Exists(Path.Combine(folder, "plain")));
        Directory.Delete(folder, recursive: true);
    }

    [TestMethod]
    public void CreateLeadingDirectories_FolderUnderTheNullDevice_FailsAndMakesNoFolder()
    {
        string folder = Directory.CreateTempSubdirectory("curl-null-device-").FullName;

        DirectoryCreationFailure? failure = OutputFileDirectories.CreateLeadingDirectories(windowsOutputPaths, folder + "/NUL/x/y", runsOnWindows: true);

        Assert.EndsWith("/NUL/x", failure!.Directory.Replace('\\', '/'));
        Assert.IsEmpty(Directory.GetFileSystemEntries(folder));
        Directory.Delete(folder, recursive: true);
    }
}
