namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="ConnectResult.IsErrorMessageEchoed" /> and <see cref="TransferResult.IsErrorMessageEchoed" />, which let a
/// handler leave out a <c>-v</c> echo the TLS provider already wrote (STD-442, BL-6709).
/// </summary>
[TestClass]
public sealed class ErrorMessageEchoedTests
{
    [TestMethod]
    public void IsErrorMessageEchoed_OfAFreshFailure_IsFalse() =>
        Assert.IsFalse(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "x").IsErrorMessageEchoed);

    [TestMethod]
    public void WithErrorMessageEchoed_SetsTheFlagOnACopyAndKeepsTheRest()
    {
        var failure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "x");

        var echoed = failure.WithErrorMessageEchoed();

        Assert.IsTrue(echoed.IsErrorMessageEchoed);
        Assert.IsFalse(failure.IsErrorMessageEchoed);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, echoed.ExitCode);
        Assert.AreEqual("x", echoed.ErrorMessage);
    }

    [TestMethod]
    public void TransferResultIsErrorMessageEchoed_DefaultsToFalseAndIsSetWithWith()
    {
        var failure = TransferResult.Failure(CurlExitCode.PeerFailedVerification, "x");

        Assert.IsFalse(failure.IsErrorMessageEchoed);
        Assert.IsTrue((failure with { IsErrorMessageEchoed = true }).IsErrorMessageEchoed);
    }
}
