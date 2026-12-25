namespace Curl.Networking;

/// <summary>Reading an <c>openssl.cnf</c> as OpenSSL's <c>CONF</c> does (BL-7301, ADR-1879).</summary>
[TestClass]
public sealed class OpenSslConfigurationFileTests
{
    private string _directory = string.Empty;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("curl-openssl-cnf-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("a = b", "b")]
    [DataRow("a=b", "b")]
    [DataRow("  a  =  b c  # note", "b c")]
    [DataRow("a = \"b # c\" # note", "b # c")]
    [DataRow("a = 'b # c'", "b # c")]
    [DataRow("a = `b`c", "bc")]
    [DataRow("a = \"b\\\"c\"", "b\"c")]
    [DataRow("a = \"b", "b")]
    [DataRow("a = \"b\\", "b")]
    [DataRow("a = b\\ ", "b")]
    [DataRow("a = b\\#c", "b#c")]
    [DataRow("a = b\\r\\n\\b\\t\\\\", "b\r\n\b\t\\")]
    [DataRow("a = b\\\nc", "bc")]
    [DataRow("a = b\\\\\nc = d", "b\\")]
    [DataRow("a = b\na = c", "c")]
    [DataRow("a =", "")]
    [DataRow("v = 1\na = x$v:y", "x1:y")]
    [DataRow("v = 1\na = x${v}y", "x1y")]
    [DataRow("v = 1\na = x$(v)y", "x1y")]
    [DataRow("a = ${ENV::LEVEL}", "3")]
    [DataRow("a = $ENV::LEVEL", "3")]
    [DataRow("a = '$v'", "$v")]
    [DataRow("other::v = 1\na = $other::v", "1")]
    [DataRow("v = 1\n[other]\nw = $v\ndefault::a = $other::w", "1")]
    [DataRow("[other]\n[default]\na = b", "b")]
    [DataRow(".pragma = dollarid:true\na = b", "b")]
    [DataRow("\n# note\n\na = b\n", "b")]
    public void Value_OfALineOpenSslTakes_IsWhatItSets(string text, string expected) =>
        Assert.AreEqual(expected, Read(text)!.Value(OpenSslConfigurationFile.DefaultSection, "a"));

    [TestMethod]
    [DataRow("a = b\nnot an assignment")]
    [DataRow("a = b\n[section")]
    [DataRow("a = b\nbad name = c")]
    [DataRow("a = b\nc = $missing")]
    [DataRow("a = b\nc = ${missing}")]
    [DataRow("v = 1\na = ${v")]
    [DataRow("v = 1\na = ${v)")]
    [DataRow("a = $")]
    [DataRow("a = ${ENV::MISSING}")]
    [DataRow(".include $missing")]
    [DataRow(".includes x")]
    public void Read_ALineOpenSslRefuses_DropsTheWholeFile(string text) => Assert.IsNull(Read(text));

    [TestMethod]
    public void Section_KeepsItsEntriesInOrder()
    {
        var file = Read("[ s ]\nb = 1\na = 2\nb = 3")!;

        CollectionAssert.AreEqual(new[] { ("a", "2"), ("b", "3") }, file.Section("s")!.ToArray());
        Assert.IsNull(file.Section("t"));
        Assert.IsNull(file.Value("t", "a"));
    }

    [TestMethod]
    public void Read_AMissingFile_HoldsNothing() =>
        Assert.IsNull(OpenSslConfigurationFile.Read(Path.Combine(_directory, "missing.cnf"), Unset)!.Value("default", "a"));

    [TestMethod]
    [DataRow(".include {0}")]
    [DataRow(".include = {0}")]
    [DataRow(".include={0}")]
    public void Read_AnInclude_GoesOnInTheSectionItStandsIn(string directive)
    {
        string part = Save("part.inc", "a = 1");

        var file = Read("[s]\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, directive, $"\"{part.Replace("\\", "\\\\", StringComparison.Ordinal)}\""));

        Assert.AreEqual("1", file!.Value("s", "a"));
    }

    [TestMethod]
    public void Read_AnIncludedDirectory_TakesItsConfigurationFilesInOrder()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "d"));
        Save("d/1.cnf", "a = 1");
        Save("d/2.conf", "a = 2");
        Save("d/3.txt", "not an assignment");

        var file = OpenSslConfigurationFile.Read(Save("openssl.cnf", ".include d"), name => name == "OPENSSL_CONF_INCLUDE" ? _directory : null);

        Assert.AreEqual("2", file!.Value("default", "a"));
    }

    [TestMethod]
    public void Read_AFileThatIncludesItself_IsRefused() =>
        Assert.IsNull(OpenSslConfigurationFile.Read(Save("openssl.cnf", ".include openssl.cnf"), name => name == "OPENSSL_CONF_INCLUDE" ? _directory : null));

    private static string? Unset(string name) => null;

    private OpenSslConfigurationFile? Read(string text) =>
        OpenSslConfigurationFile.Read(Save("openssl.cnf", text), name => name == "LEVEL" ? "3" : null);

    private string Save(string name, string text)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllText(path, text);
        return path;
    }
}
