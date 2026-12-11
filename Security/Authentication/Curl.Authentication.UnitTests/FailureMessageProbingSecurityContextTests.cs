using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Pins <see cref="FailureMessageProbingSecurityContext" /> (STD-452, ADR-1626): a first step the system context fails
/// without credentials or by refusal takes the probe's words when the probe failed the same way, and nothing else is
/// changed or probed.
/// </summary>
[TestClass]
public sealed class FailureMessageProbingSecurityContextTests
{
    private const string NoCacheMessage = "No Kerberos credentials available (default cache: FILE:/tmp/none)";

    [TestMethod]
    [DataRow(SecurityContextStatus.NoCredentials, DisplayName = "No credentials")]
    [DataRow(SecurityContextStatus.Refused, DisplayName = "Refused")]
    public async Task NextTokenAsync_FirstStepFailsAsTheProbeDoes_TakesTheProbesMessageAndDisposesIt(SecurityContextStatus status)
    {
        ScriptedSecurityContext probe = new(new SecurityContextStep(status, []) { MechanismMessage = NoCacheMessage });
        using FailureMessageProbingSecurityContext context = new(new ScriptedSecurityContext(new SecurityContextStep(status, [])), () => probe);

        SecurityContextStep step = await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);

        Assert.AreEqual(status, step.Status);
        Assert.AreEqual(NoCacheMessage, step.MechanismMessage);
        Assert.IsTrue(probe.IsDisposed);
    }

    [TestMethod]
    public async Task NextTokenAsync_ProbeFailsAnotherWay_GivesNoMessage()
    {
        ScriptedSecurityContext probe = new(new SecurityContextStep(SecurityContextStatus.NoCredentials, []) { MechanismMessage = NoCacheMessage });
        using FailureMessageProbingSecurityContext context = new(new ScriptedSecurityContext(new SecurityContextStep(SecurityContextStatus.Refused, [])), () => probe);

        SecurityContextStep step = await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);

        Assert.AreEqual(SecurityContextStatus.Refused, step.Status);
        Assert.IsNull(step.MechanismMessage);
    }

    [TestMethod]
    [DataRow(SecurityContextStatus.ContinueNeeded, DisplayName = "Token made")]
    [DataRow(SecurityContextStatus.NoMechanism, DisplayName = "No mechanism, which the router falls back on")]
    [DataRow(SecurityContextStatus.MalformedToken, DisplayName = "Malformed token")]
    public async Task NextTokenAsync_FirstStepNeitherWithoutCredentialsNorRefused_ProbesNothing(SecurityContextStatus status)
    {
        SecurityContextStep systemStep = new(status, status == SecurityContextStatus.ContinueNeeded ? [1] : []);
        using FailureMessageProbingSecurityContext context = new(new ScriptedSecurityContext(systemStep), () => throw new AssertFailedException("No probe is made."));

        SecurityContextStep step = await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);

        Assert.AreEqual(systemStep, step);
    }

    [TestMethod]
    public async Task NextTokenAsync_FirstStepAlreadyWorded_ProbesNothing()
    {
        SecurityContextStep systemStep = new(SecurityContextStatus.NoCredentials, []) { MechanismMessage = "its own words" };
        using FailureMessageProbingSecurityContext context = new(new ScriptedSecurityContext(systemStep), () => throw new AssertFailedException("No probe is made."));

        SecurityContextStep step = await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);

        Assert.AreEqual("its own words", step.MechanismMessage);
    }

    [TestMethod]
    public async Task NextTokenAsync_LaterStepRefused_ProbesNothing()
    {
        ScriptedSecurityContext system = new(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [1]), new SecurityContextStep(SecurityContextStatus.Refused, []));
        using FailureMessageProbingSecurityContext context = new(system, () => throw new AssertFailedException("No probe is made."));
        await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);

        SecurityContextStep step = await context.NextTokenAsync(new byte[] { 2 }, CancellationToken.None);

        Assert.AreEqual(SecurityContextStatus.Refused, step.Status);
        Assert.IsNull(step.MechanismMessage);
        CollectionAssert.AreEqual(new byte[] { 2 }, system.IncomingTokens[1]);
    }

    [TestMethod]
    public void WrapUnwrapIsCompletedAndDispose_PassToTheSystemContext()
    {
        ScriptedSecurityContext system = new() { IsCompleted = true };
        FailureMessageProbingSecurityContext context = new(system, () => throw new AssertFailedException("No probe is made."));

        byte[]? wrapped = context.Wrap([7], encrypt: true);
        byte[]? unwrapped = context.Unwrap([0, 8]);
        bool completed = context.IsCompleted;
        context.Dispose();

        CollectionAssert.AreEqual(new byte[] { (byte)'E', 7 }, wrapped);
        CollectionAssert.AreEqual(new byte[] { 8 }, unwrapped);
        Assert.IsTrue(completed);
        Assert.IsTrue(system.IsDisposed);
    }
}
