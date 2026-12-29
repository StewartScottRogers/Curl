using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Grpc.Client;

/// <summary>Checks that the context <c>--grpc-proto</c> gives a transfer gives every member of the transfer's own.</summary>
[TestClass]
public sealed class GrpcProtoContextTests
{
    [TestMethod]
    public void Members_OfAGrpcTransfer_AreTheTransfersOwnAndTheProtoFile()
    {
        using var cancellation = new CancellationTokenSource();
        var inner = new TransferContext
        {
            Url = CurlUrl.Parse("grpc://h/p.S/M"),
            Output = new MemoryStream(),
            Upload = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            DumpHeaderOutput = new MemoryStream(),
            ResumeFrom = 1,
            ResumeUploadFromUnknownOffset = true,
            UploadSizeIsDeclared = true,
            Range = Instance<ByteRange>(),
            RangeText = "0-1",
            MaxFileSize = 2,
            NoBody = true,
            TimeCondition = Instance<TimeCondition>(),
            RemoteTime = true,
            PostData = new byte[] { 1 },
            PostWithoutData = true,
            Credentials = new NetworkCredential("u", "p"),
            UserNameGivenEmpty = true,
            TelnetOptions = ["a"],
            TftpBlockSize = 512,
            TftpNoOptions = true,
            FtpDisableEpsv = true,
            FtpSkipPasvIp = false,
            FtpFileMethod = (FtpFileMethod)1,
            FtpCreateDirectories = true,
            FtpAccount = "account",
            FtpAlternativeToUser = "alternative",
            FtpSendPret = true,
            ListOnly = true,
            UseAscii = true,
            Append = true,
            FtpPort = "-",
            FtpUseEprt = false,
            FtpAcceptTimeout = TimeSpan.FromSeconds(1),
            FtpServerResponseTimeout = TimeSpan.FromSeconds(2),
            SslLevel = (TransportSecurityLevel)1,
            FtpSslControlOnly = true,
            FtpCommandChannelClearing = (FtpCommandChannelClearing)1,
            QuoteCommands = ["q"],
            ConvertLineEndings = true,
            CreateFileMode = UnixFileMode.UserRead,
            PathAsIs = true,
            ConnectTimeout = TimeSpan.FromSeconds(3),
            MaxTime = TimeSpan.FromSeconds(9),
            OperationStarted = 4,
            Proxy = Instance<ProxyEndpoint>(),
            NoProxy = "n",
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions(),
            Mail = Instance<MailRequestOptions>(),
            Ssh = Instance<SshOptions>(),
            TimeProvider = new OtherTimeProvider(),
            Events = DispatchProxy.Create<ITransferEvents, Unused>(),
            DiagnosticLog = DispatchProxy.Create<IDiagnosticLog, Unused>(),
            ReceiveBufferSize = 5,
            Progress = DispatchProxy.Create<ITransferProgress, Unused>(),
            CancellationToken = cancellation.Token,
        };
        ITransferContext blank = new TransferContext { Url = CurlUrl.Parse("grpc://other/p.S/M"), Output = new MemoryStream() };

        ITransferContext observed = new GrpcProtoContext(inner, "svc.proto");

        foreach (PropertyInfo member in typeof(ITransferContext).GetProperties())
        {
            Assert.AreNotEqual(member.GetValue(blank), member.GetValue(inner), $"{member.Name} is left at its default");
            Assert.AreEqual(member.GetValue(inner), member.GetValue(observed), member.Name);
        }

        Assert.AreEqual("svc.proto", ((GrpcProtoContext)observed).ProtoPath);
    }

    private static T Instance<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private sealed class OtherTimeProvider : TimeProvider;

    /// <summary>A stand-in that is only compared, never called.</summary>
    public class Unused : DispatchProxy
    {
        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException();
    }
}
