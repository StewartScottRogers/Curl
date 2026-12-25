using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins how <see cref="Pop3LoginOptions" /> reads the login options, as measured on curl
/// 8.21.0 in BL-548: <c>AUTH=USER</c> and <c>FOO=bar</c> are exit 3, <c>auth=+apop</c> works.
/// </summary>
[TestClass]
public sealed class Pop3LoginOptionsTests
{
    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(null, "Any", null)]
    [DataRow("", "Any", null)]
    [DataRow("AUTH=*", "Any", "*")]
    [DataRow("AUTH=+APOP", "Apop", null)]
    [DataRow("auth=+apop", "Apop", null)]
    [DataRow("Auth=plain", "Sasl", "PLAIN")]
    [DataRow("AUTH=SCRAM-SHA-256", "Sasl", "SCRAM-SHA-256")]
    [DataRow("AUTH=PLAIN;AUTH=+APOP", "Apop", null)]
    [DataRow("AUTH=+APOP;", "Apop", null)]
    [DataRow("AUTH=+", "Apop", null)]
    [DataRow("AUTH=+A", "Apop", null)]
    [DataRow("AUTH=+ap", "Apop", null)]
    [DataRow("AUTH=+APO", "Apop", null)]
    [DataRow("AUTH=", "Apop", null)]
    [DataRow("AUTH=PLAIN;", "Sasl", "PLAIN")]
    [DataRow("AUTH=+APOP;AUTH=PLAIN", "Apop", null)]
    [DataRow("AUTH=*;AUTH=PLAIN", "Any", "*")]
    [DataRow("AUTH=PLAIN;AUTH=*", "Any", "*")]
    public void Read_LoginOptions_AllowTheirMethod(string? options, string method, string? mechanism)
    {
        Diagnostics.Arrange("login options", options ?? "(null)");
        Pop3LoginOptions? read = Pop3LoginOptions.Read(options);
        Diagnostics.Act("read", read?.ToString() ?? "(null)");

        Diagnostics.Assert("read", new Pop3LoginOptions(Enum.Parse<Pop3LoginMethod>(method), mechanism), read?.ToString() ?? "(null)");
        Assert.AreEqual(new Pop3LoginOptions(Enum.Parse<Pop3LoginMethod>(method), mechanism), read);
    }

    [TestMethod]
    [DataRow("AUTH=USER")]
    [DataRow("AUTH=NTLM")]
    [DataRow("AUTH=+APOPX")]
    [DataRow("AUTH=+APOP+")]
    [DataRow("AUTH")]
    [DataRow(";AUTH=PLAIN")]
    [DataRow("AUTH=PLAIN;;AUTH=LOGIN")]
    [DataRow("AUTH=PLAIN;;")]
    [DataRow(";")]
    [DataRow("FOO=bar")]
    [DataRow("AUTH=PLAIN;FOO=bar")]
    public void Read_LoginOptionsCurlRefuses_IsNull(string options)
    {
        Diagnostics.Arrange("login options", options);
        Pop3LoginOptions? read = Pop3LoginOptions.Read(options);
        Diagnostics.Act("read", read?.ToString() ?? "(null)");

        Diagnostics.Assert("read", "(null)", read?.ToString() ?? "(null)");
        Assert.IsNull(read);
    }

    [TestMethod]
    [DataRow("AUTH=GSSAPI;AUTH=PLAIN", "GSSAPI,PLAIN")]
    [DataRow("auth=plain;AUTH=gssapi", "GSSAPI,PLAIN")]
    [DataRow("AUTH=PLAIN;AUTH=LOGIN;AUTH=PLAIN", "LOGIN,PLAIN")]
    public void Read_SeveralMechanisms_AllCount(string options, string expectedAllowed)
    {
        Diagnostics.Arrange("login options", options);
        Pop3LoginOptions? read = Pop3LoginOptions.Read(options);
        string allowed = string.Join(",", read!.AllowedMechanisms!.Order(StringComparer.Ordinal));
        Diagnostics.Act("method, required, allowed", read.Method + " " + read.RequiredMechanism + " " + allowed);

        Diagnostics.Assert("method", Pop3LoginMethod.Sasl, read.Method);
        Assert.AreEqual(Pop3LoginMethod.Sasl, read.Method);
        Assert.AreEqual("*", read.RequiredMechanism);
        Diagnostics.Assert("allowed", expectedAllowed, allowed);
        Assert.AreEqual(expectedAllowed, allowed);
    }

    [TestMethod]
    public void Names_SeveralMechanisms_IsTrueForEachAndFalseForOthers()
    {
        Pop3LoginOptions read = Pop3LoginOptions.Read("AUTH=GSSAPI;AUTH=PLAIN")!;

        Assert.IsTrue(read.Names("gssapi"));
        Assert.IsTrue(read.Names("PLAIN"));
        Assert.IsFalse(read.Names("LOGIN"));
    }

    [TestMethod]
    public void Names_OneMechanism_IsTrueOnlyForIt()
    {
        Pop3LoginOptions read = Pop3LoginOptions.Read("AUTH=PLAIN")!;

        Assert.IsTrue(read.Names("plain"));
        Assert.IsFalse(read.Names("LOGIN"));
    }
}
