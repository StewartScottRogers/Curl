using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// What an FTP control connection the run's connection cache keeps after a transfer remembers
/// for the next URL on it. Closing it when the cache closes it at exit sends nothing: curl
/// 8.21.0 sent <c>QUIT</c> from <c>ftp_disconnect</c> (BL-1981, ADR-0050), and curl 8.24.0
/// stopped (ADR-1646).
/// </summary>
/// <param name="loginKey">The login the connection was made for (<see cref="LoginKeyOf" />).</param>
internal sealed class FtpKeptConnection(string loginKey) : IConnectionSession
{
    /// <summary>Gets the directory the <c>PWD</c> after login named, which a reused connection changes back to.</summary>
    public string? EntryPath { get; private set; }

    /// <summary>Gets the bytes the last transfer took from the connection past its last reply, still being read when a data-connection wait left that read running.</summary>
    public Task<byte[]> UnreadBytes { get; private set; } = Task.FromResult<byte[]>([]);

    /// <summary>Gets whether an accepted <c>PROT P</c> secures every data connection.</summary>
    public bool ProtectsData { get; private set; }

    /// <summary>Gets the last <c>TYPE</c> the server accepted, <c>A</c> or <c>I</c>, or <see langword="null" /> before any.</summary>
    public char? TransferType { get; private set; }

    /// <summary>
    /// Gets curl's <c>prevpath</c>: the URL path's directory part the last transfer left the
    /// connection in, or <see langword="null" /> when it remembered none.
    /// </summary>
    public string? PreviousPath { get; private set; }

    /// <summary>
    /// Gets or sets the host the connection connected to, the URL's or a <c>--connect-to</c> entry's, which names every
    /// data connection opened beside it, or <see langword="null" /> when its connect named none.
    /// </summary>
    public string? ConnectedHost { get; set; }

    /// <summary>
    /// Gets or sets whether the server refused <c>EPSV</c> on this connection, so later transfers
    /// on it send <c>PASV</c> straight away, as curl 8.22.0 clears the connection's
    /// <c>ftp_use_epsv</c> (BL-2236).
    /// </summary>
    public bool EpsvRefused { get; set; }

    /// <summary>
    /// Gets or sets whether the server refused <c>EPRT</c> on this connection, so later transfers
    /// on it send <c>PORT</c> straight away, as curl 8.22.0 clears the connection's
    /// <c>ftp_use_eprt</c> (BL-2236).
    /// </summary>
    public bool EprtRefused { get; set; }

    /// <summary>
    /// The login a transfer needs, which a kept connection must have been made for, as curl
    /// 8.21.0 reuses an FTP connection only for the same user, password, account,
    /// alternative-to-user command and TLS level.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The key.</returns>
    public static string LoginKeyOf(ITransferContext context) =>
        string.Join('\0', context.Credentials?.UserName, context.Credentials?.Password, context.FtpAccount, context.FtpAlternativeToUser, FtpTlsRequirements.Of(context), context.FtpCommandChannelClearing);

    /// <summary>
    /// Gets or sets the connection <c>AUTH</c> secured over the pooled one, which a reused
    /// transfer talks on, as curl 8.22.0 keeps an explicit FTPS
    /// control connection in TLS for the next URL (CGR-165, BL-3694), and the chain its handshake reported,
    /// which a certificate check judges before the reuse (ADR-1715); <see langword="null" />
    /// when the session talks on the pooled connection itself.
    /// </summary>
    public InPlaceTlsUpgrade? SecuredControl { get; set; }

    /// <inheritdoc />
    InPlaceTlsUpgrade? IConnectionSession.TlsUpgrade => SecuredControl;

    /// <summary>Tells whether the connection was made for the login <paramref name="key" /> names.</summary>
    /// <param name="key">A transfer's <see cref="LoginKeyOf" />.</param>
    /// <returns><see langword="true" /> when the logins match.</returns>
    public bool Serves(string key) => key == loginKey;

    /// <summary>Records what the transfer that leaves the connection intact knows of it.</summary>
    /// <param name="entryPath">The entry path.</param>
    /// <param name="protectsData">Whether data connections are TLS.</param>
    /// <param name="transferType">The type last accepted.</param>
    /// <param name="previousPath">The directory part remembered, or <see langword="null" />.</param>
    /// <param name="unreadBytes">The bytes taken from the connection past the last reply, which the next transfer reads first.</param>
    public void Remember(string? entryPath, bool protectsData, char? transferType, string? previousPath, Task<byte[]> unreadBytes)
    {
        EntryPath = entryPath;
        ProtectsData = protectsData;
        TransferType = transferType;
        PreviousPath = previousPath;
        UnreadBytes = unreadBytes;
    }

    /// <summary>Does nothing: curl 8.24.0 closes a kept control connection without sending <c>QUIT</c>.</summary>
    /// <param name="cancellationToken">Unused.</param>
    /// <returns>A completed task.</returns>
    public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
}
