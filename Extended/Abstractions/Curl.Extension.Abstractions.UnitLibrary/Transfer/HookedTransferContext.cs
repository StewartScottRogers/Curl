namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// The context an extension's <see cref="TransferHookingProtocolHandler" /> gives curl's handler: the
/// transfer's own context, but with the hooks' request headers after curl's and the response body
/// written through the hooks' streams (ADR-1007); also the context a hook's
/// <see cref="TransferContextOutputs.WithOutputs" /> gives, with the response written where the hook chose (ADR-1019),
/// and the one <see cref="TransferContextRequestSigning.WithRequestSigner" /> gives (ADR-1454).
/// </summary>
/// <param name="inner">The transfer's own context.</param>
/// <param name="output">Where the handler writes the response body: the outermost hook's stream.</param>
/// <param name="headerOutput">Where the handler writes the headers <c>-i</c> shows.</param>
/// <param name="dumpHeaderOutput">Where the handler writes the headers <c>-D</c> saves.</param>
/// <param name="http">The HTTP options with the hooks' request headers added, or <see langword="null" /> for a transfer that has none.</param>
internal sealed class HookedTransferContext(ITransferContext inner, Stream output, Stream? headerOutput, Stream? dumpHeaderOutput, HttpRequestOptions? http) : IWrappingTransferContext
{
    /// <summary>Gets the signer of the further requests the handler makes, or <see langword="null" /> for none.</summary>
    public RequestHeadersSigner? Signer { get; init; }

    public ITransferContext Inner => inner;
    public CurlUrl Url => inner.Url;
    public Stream Output => output;
    public Stream? Upload => inner.Upload;
    public long? ResumeFrom => inner.ResumeFrom;
    public bool ResumeUploadFromUnknownOffset => inner.ResumeUploadFromUnknownOffset;
    public ByteRange? Range => inner.Range;
    public string? RangeText => inner.RangeText;
    public long? MaxFileSize => inner.MaxFileSize;
    public bool NoBody => inner.NoBody;
    public TimeCondition? TimeCondition => inner.TimeCondition;
    public bool RemoteTime => inner.RemoteTime;
    public Stream? HeaderOutput => headerOutput;
    public Stream? DumpHeaderOutput => dumpHeaderOutput;
    public ReadOnlyMemory<byte>? PostData => inner.PostData;
    public bool PostWithoutData => inner.PostWithoutData;
    public System.Net.NetworkCredential? Credentials => inner.Credentials;
    public IReadOnlyList<string> TelnetOptions => inner.TelnetOptions;
    public int? TftpBlockSize => inner.TftpBlockSize;
    public bool TftpNoOptions => inner.TftpNoOptions;
    public bool FtpDisableEpsv => inner.FtpDisableEpsv;
    public bool FtpSkipPasvIp => inner.FtpSkipPasvIp;
    public FtpFileMethod FtpFileMethod => inner.FtpFileMethod;
    public bool FtpCreateDirectories => inner.FtpCreateDirectories;
    public string? FtpAccount => inner.FtpAccount;
    public string? FtpAlternativeToUser => inner.FtpAlternativeToUser;
    public bool FtpSendPret => inner.FtpSendPret;
    public bool ListOnly => inner.ListOnly;
    public bool UseAscii => inner.UseAscii;
    public bool Append => inner.Append;
    public string? FtpPort => inner.FtpPort;
    public bool FtpUseEprt => inner.FtpUseEprt;
    public TimeSpan FtpAcceptTimeout => inner.FtpAcceptTimeout;
    public TimeSpan FtpServerResponseTimeout => inner.FtpServerResponseTimeout;
    public TransportSecurityLevel SslLevel => inner.SslLevel;
    public bool FtpSslControlOnly => inner.FtpSslControlOnly;
    public FtpCommandChannelClearing FtpCommandChannelClearing => inner.FtpCommandChannelClearing;
    public IReadOnlyList<string> QuoteCommands => inner.QuoteCommands;
    public bool ConvertLineEndings => inner.ConvertLineEndings;
    public UnixFileMode CreateFileMode => inner.CreateFileMode;
    public bool PathAsIs => inner.PathAsIs;
    public TimeSpan? ConnectTimeout => inner.ConnectTimeout;
    public TimeSpan? MaxTime => inner.MaxTime;
    public long? OperationStarted => inner.OperationStarted;
    public ProxyEndpoint? Proxy => inner.Proxy;
    public string? NoProxy => inner.NoProxy;
    public MailRequestOptions? Mail => inner.Mail;
    public SshOptions? Ssh => inner.Ssh;
    public TimeProvider TimeProvider => inner.TimeProvider;
    public ITransferEvents Events => inner.Events;
    public ITransferProgress Progress => inner.Progress;
    public CancellationToken CancellationToken => inner.CancellationToken;
    public HttpRequestOptions? Http => http;
    public IDiagnosticLog DiagnosticLog => inner.DiagnosticLog;
    public long ReceiveBufferSize => inner.ReceiveBufferSize;
}
