namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins the longest path an <c>smb://</c> open request carries: its bytes, NUL included, may fill
/// <see cref="SmbOpenRequest.MaxByteCount" /> exactly and no more.
/// </summary>
[TestClass]
public sealed class SmbOpenRequestTests
{
    [TestMethod]
    public void Encode_PathFillingTheByteLimit_IsEncoded()
    {
        byte[] path = new byte[SmbOpenRequest.MaxByteCount - 1];
        Array.Fill(path, (byte)'a');

        Assert.IsNotNull(SmbOpenRequest.Encode(path, userId: 1, treeId: 1, SmbOpenPurpose.Read));
    }

    [TestMethod]
    public void Encode_PathOneByteOverTheLimit_IsRefused()
    {
        byte[] path = new byte[SmbOpenRequest.MaxByteCount];
        Array.Fill(path, (byte)'a');

        Assert.IsNull(SmbOpenRequest.Encode(path, userId: 1, treeId: 1, SmbOpenPurpose.Read));
    }
}
