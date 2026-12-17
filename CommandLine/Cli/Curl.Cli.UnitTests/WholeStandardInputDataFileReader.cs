namespace Curl.Cli;

/// <summary>An <see cref="IDataFileReader"/> that can only read all of standard input, so the interface's default <c>ReadStandardInputUpTo</c> is the one used.</summary>
/// <param name="standardInput">Everything standard input holds.</param>
internal sealed class WholeStandardInputDataFileReader(byte[] standardInput) : IDataFileReader
{
    public bool TryReadFile(string path, out byte[] contents)
    {
        contents = [];
        return false;
    }

    public byte[] ReadStandardInput() => standardInput;

    public bool TryReadModificationTime(string path, out DateTimeOffset modificationTime, out string? failureReason)
    {
        modificationTime = default;
        failureReason = null;
        return false;
    }
}

[TestClass]
public sealed class WholeStandardInputDataFileReaderTests
{
    [TestMethod]
    [DataRow(2, "ab")]
    [DataRow(4, "abcd")]
    [DataRow(9, "abcd")]
    public void ReadStandardInputUpTo_DefaultImplementation_KeepsTheFirstBytesUpToTheLimit(int limit, string expected)
    {
        IDataFileReader reader = new WholeStandardInputDataFileReader("abcd"u8.ToArray());

        byte[] read = reader.ReadStandardInputUpTo(limit);

        CollectionAssert.AreEqual(System.Text.Encoding.ASCII.GetBytes(expected), read);
    }
}
