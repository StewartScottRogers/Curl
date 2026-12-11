namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="SecurityContextStep.MechanismMessage" />: none by default, and kept by a copy (STD-452).</summary>
[TestClass]
public sealed class SecurityContextStepTests
{
    [TestMethod]
    public void MechanismMessage_NotGiven_IsNull()
    {
        SecurityContextStep step = new(SecurityContextStatus.Refused, []);

        Assert.IsNull(step.MechanismMessage);
    }

    [TestMethod]
    public void MechanismMessage_Given_IsKeptByACopy()
    {
        SecurityContextStep step = new(SecurityContextStatus.NoCredentials, []) { MechanismMessage = "No Kerberos credentials available (default cache: FILE:/tmp/none)" };

        SecurityContextStep copy = step with { Token = [] };

        Assert.AreEqual("No Kerberos credentials available (default cache: FILE:/tmp/none)", copy.MechanismMessage);
        Assert.AreEqual(SecurityContextStatus.NoCredentials, copy.Status);
    }
}
