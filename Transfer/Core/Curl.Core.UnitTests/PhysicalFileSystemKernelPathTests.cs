using Curl.Core.FileSystem;
using Curl.Protocol.Abstractions;

namespace Curl.Core.UnitTests;

[TestClass]
public sealed class PhysicalFileSystemKernelPathTests
{
    [TestMethod]
    public async Task OpenForWriteAsync_APathWithDotDot_IsGivenToTheKernelAsItStands_Std633()
    {
        string directory = Directory.CreateTempSubdirectory("curl-kernel-").FullName.Replace('\\', '/');
        try
        {
            Directory.CreateDirectory($"{directory}/sub");
            KernelPathCalls calls = new();
            PhysicalFileSystem fileSystem = new() { PathFiles = new PathAsGivenFiles(true, calls) };
            string path = $"{directory}/sub/../t";

            FileOpenResult written = await fileSystem.OpenForWriteAsync(path, FileWriteMode.CreateNew, UnixFileMode.UserRead | UnixFileMode.UserWrite, CancellationToken.None);
            await using (Stream content = written.Content!)
            {
                content.WriteByte((byte)'x');
            }

            Assert.AreEqual(path, calls.Opened.Single());
            Assert.AreEqual("x", File.ReadAllText($"{directory}/t"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
