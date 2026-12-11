using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins fitness finding STD-392 (BL-6613, ADR-1579): <c>-T -</c> with standard input redirected from a
/// regular file is taken back to its start for an authentication retry, so the whole file is
/// resent as curl's <c>lseek</c> of stdin lets it; a pipe is not.
/// </summary>
[TestClass]
public sealed class FitnessStd392Tests
{
    private static readonly byte[] Content = [10, 20, 30, 40, 50];

    [TestMethod]
    public void Over_SeekableStandardInput_GivesAnUploadThatRewindsToItsStart()
    {
        using MemoryStream file = new(Content);

        using StandardInputUploadStream upload = StandardInputUploadStream.Over(file, () => null);

        Assert.IsInstanceOfType<IUploadRewinder>(upload);
    }

    [TestMethod]
    public void Over_PipeStandardInput_GivesAnUploadThatIsNeverRewound()
    {
        using MemoryStream pipe = new UnseekableInput(Content);

        using StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => null);

        Assert.IsNotInstanceOfType<IUploadRewinder>(upload);
    }

    [TestMethod]
    public void Over_PipeWhoseDescriptorSeeks_GivesAnUploadThatRewindsThroughTheDescriptor()
    {
        using MemoryStream pipe = new UnseekableInput(Content);
        using MemoryStream descriptor = new(Content);

        using StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => descriptor);

        Assert.IsInstanceOfType<IUploadRewinder>(upload);
    }

    [TestMethod]
    public void RewindToStart_AfterTheWholeFileWasRead_ResendsTheWholeFile()
    {
        using MemoryStream file = new(Content);
        using StandardInputUploadStream upload = StandardInputUploadStream.Over(file, () => null);
        byte[] first = new byte[Content.Length];
        _ = upload.Read(first, 0, first.Length);
        IUploadRewinder rewinder = (IUploadRewinder)upload;

        string? failure = rewinder.RewindToStart();
        byte[] second = new byte[Content.Length];
        int read = upload.Read(second, 0, second.Length);

        Assert.IsNull(failure);
        Assert.IsTrue(rewinder.HasBeenRead);
        Assert.AreEqual(Content.Length, read);
        CollectionAssert.AreEqual(Content, second);
    }

    [TestMethod]
    public async Task RewindToStart_OverAPipeWhoseDescriptorSeeks_ReadsTheDescriptorFromItsStart()
    {
        using MemoryStream pipe = new UnseekableInput(Content);
        using MemoryStream descriptor = new(Content);
        await using StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => descriptor);
        _ = await upload.ReadAsync(new byte[Content.Length].AsMemory(), TestContext.CancellationToken);
        descriptor.Position = Content.Length;

        string? failure = ((IUploadRewinder)upload).RewindToStart();
        byte[] resent = new byte[Content.Length];
        _ = await upload.ReadAsync(resent.AsMemory(), TestContext.CancellationToken);

        Assert.IsNull(failure);
        CollectionAssert.AreEqual(Content, resent);
    }

    [TestMethod]
    public void RewindToStart_WhenTheSeekFails_GivesCurlsSeekFailureMessage()
    {
        using MemoryStream pipe = new UnseekableInput(Content);
        using StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => new FailingSeekInput());

        string? failure = ((IUploadRewinder)upload).RewindToStart();

        Assert.AreEqual("seek callback returned error 2", failure);
    }

    [TestMethod]
    public void RewindToStart_WhenTheDescriptorCannotSeek_GivesCurlsSeekFailureMessage()
    {
        using MemoryStream pipe = new UnseekableInput(Content);
        using StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => new UnsupportedSeekInput());

        string? failure = ((IUploadRewinder)upload).RewindToStart();

        Assert.AreEqual("seek callback returned error 2", failure);
    }

    [TestMethod]
    public void Dispose_OfADescriptorOpenedForTheUpload_DisposesIt()
    {
        MemoryStream pipe = new UnseekableInput(Content);
        MemoryStream descriptor = new(Content);
        StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => descriptor);

        upload.Dispose();

        Assert.IsFalse(descriptor.CanRead);
        Assert.IsTrue(pipe.CanRead);
        pipe.Dispose();
    }

    [TestMethod]
    public void Dispose_FromAFinalizer_LeavesTheDescriptorToItsOwnFinalizer()
    {
        using MemoryStream pipe = new UnseekableInput(Content);
        using MemoryStream descriptor = new(Content);
        StandardInputUploadStream upload = StandardInputUploadStream.Over(pipe, () => descriptor);
        System.Reflection.MethodInfo dispose = upload.GetType().GetMethod(
            "Dispose", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, [typeof(bool)])!;

        _ = dispose.Invoke(upload, [false]);

        Assert.IsTrue(descriptor.CanRead);
    }

    [TestMethod]
    public void Dispose_OfStandardInputItself_LeavesItOpen()
    {
        using MemoryStream file = new(Content);
        StandardInputUploadStream upload = StandardInputUploadStream.Over(file, () => null);

        upload.Dispose();

        Assert.IsTrue(file.CanRead);
    }

    public TestContext TestContext { get; set; } = null!;

    private sealed class UnseekableInput(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    private sealed class FailingSeekInput : MemoryStream
    {
        public override long Position
        {
            get => base.Position;
            set => throw new IOException("seek failed");
        }
    }

    private sealed class UnsupportedSeekInput : MemoryStream
    {
        public override long Position
        {
            get => base.Position;
            set => throw new NotSupportedException();
        }
    }
}
