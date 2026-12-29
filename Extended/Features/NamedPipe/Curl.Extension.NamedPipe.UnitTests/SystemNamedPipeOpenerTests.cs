namespace Curl.Extension.NamedPipe;

/// <summary>Checks when <see cref="SystemNamedPipeOpener" /> calls a connect that timed out a missing pipe.</summary>
[TestClass]
public sealed class SystemNamedPipeOpenerTests
{
    [TestMethod]
    [DataRow(".", false, true)]
    [DataRow(".", true, false)]
    [DataRow("server", false, false)]
    [DataRow("server", true, false)]
    public void IsMissingLocalPipe_Name_IsMissingOnlyWhenLocalAndNotThere(string server, bool exists, bool expected)
    {
        List<string> lookedFor = [];

        bool missing = SystemNamedPipeOpener.IsMissingLocalPipe(new NamedPipeName(server, "docker_engine"), path =>
        {
            lookedFor.Add(path);
            return exists;
        });

        Assert.AreEqual(expected, missing);
        CollectionAssert.AreEqual(server == "." ? new[] { @"\\.\pipe\docker_engine" } : [], lookedFor);
    }
}
