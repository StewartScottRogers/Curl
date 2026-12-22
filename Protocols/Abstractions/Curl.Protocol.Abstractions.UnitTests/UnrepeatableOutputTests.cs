namespace Curl.Protocol.Abstractions;

[TestClass]
public sealed class UnrepeatableOutputTests
{
    [TestMethod]
    public async Task FlushDeclaringUnrepeatableAsync_DeclaresForThatFlushAlone()
    {
        using var output = new DeclarationRecordingStream();

        await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, CancellationToken.None);
        await output.FlushAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { true, false }, output.DeclaredAtEachFlush);
        Assert.IsFalse(UnrepeatableOutput.IsDeclared);
    }

    [TestMethod]
    public async Task FlushDeclaringUnrepeatableAsync_NullOutput_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(null!, CancellationToken.None));

    private sealed class DeclarationRecordingStream : MemoryStream
    {
        public List<bool> DeclaredAtEachFlush { get; } = [];

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            DeclaredAtEachFlush.Add(UnrepeatableOutput.IsDeclared);
            return Task.CompletedTask;
        }
    }
}
