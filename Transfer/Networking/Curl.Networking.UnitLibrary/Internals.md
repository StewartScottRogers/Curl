# Curl.Networking.UnitLibrary: internals

How this project works, by type and feature. Its rules are in `CLAUDE.md` beside this file.

Phase 1.

Sockets, DNS, TLS via SslStream, proxy and SOCKS handling, connection reuse: the
production implementations of the transport contracts in
`Curl.Protocol.Abstractions.UnitLibrary` (ADR-0005). It references that project,
`Curl.Tls.UnitLibrary`, the hand-built TLS client (ADR-0120, ADR-0140), `Curl.Quic.UnitLibrary`,
the hand-built QUIC client (ADR-0180), `Curl.Http2.UnitLibrary`, whose `Http2Connection` carries the CONNECT stream of
an h2 HTTPS proxy tunnel (`Http2ProxyTunnelConnection`; a proxy that resets, refuses or closes that stream fails the connect with
exit 56 or 7, or an open tunnel's reads and writes with `HttpProxyTunnelEndedException`, ADR-1686; a read and a write may run at
the same time: both wait on the tunnel's one receive of the next frame, a write for window and a read for data, and
`Http2TunnelFrameConnection` queues what is sent so that no receive waits for a send, ADR-1710), and `Curl.Kerberos.UnitLibrary`, whose KDC transport and SRV lookup it implements, and nothing
else: `KerberosKdcSocketTransport` moves a KDC's UDP datagram through an `IDatagramConnector`
(one-second reply wait) and its TCP stream through an `IConnector` (the stream owns and
disposes the connection, `ConnectionStream`'s `ownsConnection`), and `KerberosDnsSrvLookup`
answers SRV lookups through `DnsServerResolver.ResolveServiceAsync` (BL-527, ADR-0176).
`KerberosKdcProxyHttpsTransport` posts an `https://` KDC's `KDC-PROXY-MESSAGE` (BL-882) over a
plain TCP connection from its `IConnector` (`UseTls: false`) secured by its own
`IKerberosKdcProxyTlsClient`, `KerberosKdcProxyTlsClient` in production, so the transfer's `-k`,
`--cacert` and `--capath` never apply to a KDC proxy (ADR-0300, BL-1063): the certificate must name
the host and lead to the realm's `http_anchors` roots, which `KerberosHttpAnchorLoader` loads as
MIT's `load_anchor` does, or to the system's trust store when there are none. Any failure, an
anchor that cannot be loaded included, is an `IOException`, so the sender tries the next KDC.

Per ADR-0140 and ADR-0162 (BL-708) there are two TLS providers, and `TlsClientRouting.Choose`
picks one from a `TlsClientOptions` as one pure function: `HandBuiltTlsProvider` when a row of
ADR-0140's table holds (today a `MaximumVersion` of TLS 1.0 or 1.1, `RequireCertificateStatus`
for `--cert-status` by ADR-0191, and `Curves` or `SignatureAlgorithms` by ADR-0151, and `SslSessionsFile` for `--ssl-sessions` by ADR-0319, whose `TlsSessionCache` the hand-built provider keeps each TLS 1.3 session in as it arrives and offers the run's next connection the oldest from, or one TLS 1.2 session held for the run alone and offered again and again (`HeldTls12Session`, BL-7291), for at most 25 servers, a new one taking the place of the one least recently resumed (`MaximumPeers`, ADR-1927), each under a `PeerKey` naming the server and route (the connection's `TlsSessionPeer`, which `TcpConnector` gives and the pool keeps; no session when it is unknown, ADR-1877) and every setting the server was checked with (`TlsSessionVerificationKey`, shared with `SslStreamSessionPartitions`, ADR-1801), so another port, proxy, pin, CRL, CA or cipher list makes a full handshake; in the OpenSSL build a resumed handshake reports what the full handshake behind its session found (`OfferedSession`, ADR-1918): the verify result, which a session file holds in `verify_result [5]`, the server's certificate without its chain, the pin's hash and, below TLS 1.3, the key exchange group, and without `-k` a session with another verify result than 0 is not offered; and `Ech` (any mode `EchModes.Of` does not read as `Off`) for `--ech` by ADR-0327, where `EchOffer` decides the TLS 1.3 hello's GREASE or ECH configuration (the `ecl:` list, else the host's HTTPS record through `IEchConfigListLookup`, which `DohDnsResolver` implements), `hard` without a usable one is exit 35 and a rejected offer exit 101 (per ADR-0359, BL-1107, measured with curl 8.21.0 on OpenSSL 4.0.0: `pn:` or `ecl:` without a mode is `hard`, a usable list below TLS 1.3 is exit 35 with OpenSSL's `no protocols available`, and per ADR-0461 (BL-1950) a usable list makes the hello TLS 1.3 alone, so a TLS 1.2 ServerHello is exit 35 with OpenSSL's `unsupported protocol`, `EchOffer.InfoLines` are curl's `ECH:` setup lines written before the hello, and exit 101 writes `EchRetryConfigsText.Rejected`'s lines, the server's `retry_configs` in base64 and `for <inner> from <outer>, 424 -106` or `ECH: no retry_configs (rv = 1)`, and OpenSSL's `ech required` text; GREASE a server answers with `retry_configs` puts `got retry-configs` in the result and `EchRetryConfigsText.Grease`'s lines in `TlsHandshakeEvent.EchRetryConfigLines`, BL-1171), and `NoSessionId` for `--no-sessionid` and `AllowBeast` with a TLS 1.0 minimum for `--ssl-allow-beast` by ADR-0330 (BL-713): the hand-built provider offers and keeps the run's `TlsSessionCache` sessions by default, `--ssl-sessions` or not, none under `NoSessionId`, only an FTP control connection's to its own data connections under `ResumesOnlyFtpControlSession` (a certificate check of an extension is active, ADR-1690); `TlsSessionSources` keeps the finished handshakes an FTP data connection resumes from, and past 25 drops the oldest whose connection has closed (ADR-1927), and `AllowBeast` turns off the TLS 1.0 CBC empty fragment (`InsertsEmptyFragment`), and `AllowEarlyData` for `--tls-earlydata` by ADR-0337 (BL-1105): on a resumed TLS 1.3 session allowing early data with an offered ALPN protocol the provider returns an `EarlyDataTlsConnection`, whose first write runs the handshake carrying it as 0-RTT early data, a failure thrown as `DeferredTlsHandshakeFailedException`; each option task
adds its row and a data row in `TlsClientRoutingTests`; `KeyLogFile`, the OpenSSL build's `SSLKEYLOGFILE`, is ADR-0518's row (BL-2327): the provider hands `Curl.Tls`'s TLS 1.2 and TLS 1.3 settings one `NssKeyLogFile`, which appends each `CLIENT_RANDOM` line and each TLS 1.3 traffic secret line (BL-2339) and skips a file it cannot write; an OpenSSL-build connection with a client certificate (`ClientCertificate` or `ClientCertificateBlob`) is ADR-1661's row (BL-6880), which ADR-1676 widened to `-k` (BL-6974), because `SslStream` on Linux sends the certificate before it judges the server's chain, and without the intermediates its file held; and every other OpenSSL-build connection by ADR-1878 (BL-7274), because `SslStream` on Linux ends a renegotiation in which the server sends data before it reads the new ClientHello), `SslStreamTlsProvider` otherwise, so only in the Schannel build. There a client certificate from a file or from memory is
ADR-2034's row (BL-7586): `ClientCertificateLoader` keeps its private key in memory alone, which `SslStream` refuses to sign with on
Windows, so only a certificate of a Windows store is presented by `SslStream`; `SslStreamTlsProvider` hands the handshake over itself
when a caller made it without asking `Choose`. In the Schannel build the hand-built client is held to the TLS settings an administrator
set in Windows (BL-7590, ADR-2042): the public constructors of both providers put `WindowsTlsPolicy`, read once from the registry
through `IWindowsTlsSettingsReader`, beside the options, and `WindowsTlsOffer` narrows the profile and the version range
to it; nothing left to offer is exit 35 before a byte is sent. Per
ADR-0284 (BL-709) `CurvesAndSignatureAlgorithms.Apply` reads `--curves` through `OpenSslGroupList`
and `--sigalgs` through `OpenSslSignatureAlgorithmList` (OpenSSL 3.5's syntax on every platform)
and swaps the result into the profile's `supported_groups`, `key_share` and `signature_algorithms` in the OpenSSL build; the Schannel build ignores both, as curl 8.22.0 Schannel does (ADR-0874, BL-3305);
a refused value is exit 59 and an empty list exit 35, with OpenSSL's text. With `--cert-status` the hand-built
client asks for the stapled OCSP response and a rejected one is exit 91 with
`CertificateStatusFailureMessages`' text on every platform; a good, revoked or unknown status is
also reported as `-v`'s `SSL certificate status: ...` info line by `CertificateStatusText`
(ADR-0335), after the handshake event or before the exit 91 failure, whose text is an info line on every build too.
`StapledCertificateStatus` looks for the issuer in the chain that verified, so a server need not send it (ADR-1795). On Windows
`RequireCertificateStatus` is set over TCP only when the group asks for HTTP/3 (ADR-1822). Per ADR-0191 `--ssl-auto-client-cert`
(`TlsClientOptions.AutoClientCertificate`) without `--cert` makes `ClientCertificateLoader.Load`
present the certificate `AutomaticClientCertificate.Choose` takes from `CurrentUser\MY` in the
OpenSSL build; the Schannel build keeps every qualifying certificate (`ChooseAll`) and chooses at the
server's CertificateRequest the first that chains to an authority it names, or the first when it names
none, in both providers (`SslStreamTlsProvider.ToCertificateSelection`, and the hand-built
`AutomaticClientCertificateChoice` as `Curl.Tls`'s `TlsClientCertificateChooser`, BL-6423, BL-6614,
ADR-1605); `HandBuiltTlsProviderTests.CertificateStatus` drives it against `Fakes/Tls13Server`,
a copy of `Curl.Tls.UnitTests`' in-memory TLS 1.3 server and OCSP response builder. Both
implement `ITlsProviderWithWarnings`. Both answer `TermsOfOwnQuicHandshake`, for a handler that runs a QUIC handshake itself (`webtransport`, `--dns-transport quic`), through `QuicTlsOptions`, which also reads the engine, version, cipher, `--curves` and `--cert` options for `QuicDialer` and adds the certificate's issuer as it does (ADR-2057, ADR-1735), with the judge of the stapled OCSP response under `--cert-status` (`ServerCertificateVerification.RefusalOfStapledStatus`, ADR-2061), and `TermsOfOwnTls12Handshake`, for a handler that runs a TLS 1.2 or DTLS 1.2
handshake itself (`coaps`), through `OwnTls12HandshakeTerms`: the suites `--ciphers` and Windows' settings leave, the groups and signature schemes `--curves`, `--sigalgs` and Windows leave (ADR-2065), and the `--cert` certificate to sign with, sent with the issuer its trust anchors list in the OpenSSL build (ADR-1735),
or the refusal of `--engine` there (exit 53 or 66, before anything else is read) or of a version range without TLS 1.2 (ADR-2054), and the same judge of the stapled OCSP response under `--cert-status` (ADR-2063). `HandBuiltTlsProvider` runs `TlsClientConnection` (one
ClientHello offering TLS 1.3 and TLS 1.2, TLS 1.2 the default minimum, ADR-0205) for a range
spanning both, `Tls13ClientConnection` for a TLS 1.3 minimum and `Tls12ClientConnection` for a
ceiling below TLS 1.3, over the internal `ConnectionStream`, and returns a `HandBuiltTlsConnection`. In the Schannel build, over TLS 1.2, once the server has asked for a client certificate and until plaintext comes, that connection names whichever alert ends a read `SEC_E_DECRYPT_FAILURE`, asks how the connection ends under `-k` too (a reset is the aborted receive), and, after a send that met the reset, still reads a response already waiting, while a read that finds only the alert or the reset fails with `RequestMetResetException`, so the send failure stands, exit 55, for the request head and for the body; under `-k` it also reads ahead there, as over TLS 1.3, so a response sent just before a reset is not discarded unread (BL-7630, BL-7638, ADR-1558). In either Schannel client a refused handshake's lost receive is `Connection was aborted` once something was written and `Connection was reset` with nothing written, as for an `imaps` greeting (BL-7631). A receive failure either client words itself from a socket error keeps the failed read in `MissingCloseNotifyException.ReadFailure`, so the HTTP handler, on Windows over TLS with nothing received, ends an upload that reset stops with the send failure, exit 55 (BL-7643, ADR-1558).
Per ADR-0235 (BL-820) its ClientHello is the platform curl's measured profile, `ClientHelloProfile.Schannel`
for the Schannel build and `ClientHelloProfile.OpenSsl` for the OpenSSL build, turned into the TLS
settings by `ClientHelloProfileMapping`: the profile's extension order and fixed extensions, its lists
cut to the signature schemes and groups the client can honour, and the options changing only the lists
(below a TLS 1.3 ceiling the order stays `Curl.Tls`'s, BL-941). `HandBuiltTlsProviderTests.ClientHello`
captures the first record and rebuilds it from the profile. Both providers judge the server's certificate with
`ServerCertificateVerification` (trust anchors, tolerated chain errors, each build's name check,
exit 60 and 77); the hand-built path reaches it through `HandBuiltCertificateVerifier`, which
builds the chain and the `SslPolicyErrors` `SslStream` would. Per ADR-1661 (BL-6880, STD-471) the OpenSSL build
without `-k` (`ServerCertificateVerification.VerifiesChainInHandshake`) refuses a chain that fails verification
inside the handshake, as curl 8.24.0's `SSL_VERIFY_PEER` does: `Judge` words its refusal `SSL certificate problem:
<reason>` (`IsRefusedInHandshake`; `VerifyPeer` keeps the post-handshake `SSL certificate OpenSSL verify result:
<reason> (<code>)`), `HandBuiltCertificateVerifier` refuses it at the server's Certificate with
`OpenSslVerifyAlert.Of(verify result)`, OpenSSL's `ssl_x509err2alert` alert, and keeps it as
`AlertRefusingChainInHandshake`, so the `-v` trace holds the sent alert in place of its record header
(`HoldAlertRefusingChainInHandshake`, `HoldSentAlertInPlaceOfItsRecordHeader`) and the
failed handshake reports nothing negotiated; a name or pin refusal is still held back until the handshake ends. Per ADR-1817
(BL-7223) a chain refused for `certificate signature failure` over TCP is instead exit 35 with verify result 1 and
`TLS connect error:` naming OpenSSL's error (`OpenSslSignatureFailure`, by the issuer's key: the provider's for EC and
EdDSA, the first check the decrypted block fails for RSA), alerted as `decrypt_error`; QUIC (`IsOverQuic`) keeps the verify result's 60.
Per ADR-1804 (BL-7213) `ReadTrustAnchors` gives both builds a chain policy without downloads or revocation checks under `-k`:
Windows would otherwise fetch the issuer a certificate names on the handshake's own thread, up to about 15 seconds past `-m`.
Per ADR-1997 (BL-7040, STD-551) the OpenSSL build refuses in OpenSSL's order: the chain's building, purpose and extensions, the
revocation lists, then signature, dates and name constraints, the host name last. A listed intermediate that is the anchor must be
in date, and with `--crlfile` it is no anchor (verify result 2). Where a platform's chain engine leaves an out-of-date issuer
out of a partial chain, as macOS's does, `OpenSslVerifyResult.OmittedOutOfDateIssuers` finds it among the certificates given to
the chain and refuses it for its dates (BL-7693). `SharedTrustAnchorNotingTransferEvents` marks the trust of an
origin that shares its HTTPS proxy's anchors, which `-v` then names once (ADR-1998).
Per ADR-1684 (BL-6975, STD-519) the OpenSSL build's `Judge` also holds the chain to `SecurityLevel`, OpenSSL's
level 2, what the system's `openssl.cnf` sets instead, or what `@SECLEVEL=` in the handshake's own `--ciphers` sets (`OpenSslSecurityLevel`; no option changes it over HTTP/3):
`CertificateSecurityLevel` rates each key and signature, and one below the level is exit 60 with verify result 66 (the
server's key, ahead of every other fault, and reported under `-k` too), 67 (an issuer's key) or 68 (a signature below
the trust anchor's), ahead of dates, names, name constraints and `--crlfile` lists but after an untrusted chain, a wrong purpose and a
non-CA issuer. Per ADR-1734 (BL-7074) `ClientCertificateLoader` holds the keys of a `--cert` file to the same level, not its signatures: a
weak one is exit 58 before the private key is read, but a PKCS#12 file's weak further certificate only ends the handshake
(`TlsClientCertificate.IsChainRefused`, exit 35) once the server asks.
Every chain build this project makes
itself goes through `CertificateChainBuild`: .NET on Linux throws for OpenSSL's error 1 (a name
constraint that does not decode), which it answers as a refused, empty chain whose verify result is
1 (ADR-1446, BL-6061); `SslStream`'s own build inside a handshake does not go through it, so when that
build throws, the OpenSSL build's `SslStreamTlsProvider` recognises it through
`CertificateChainBuild.EndedHandshakeAsUnspecified` and answers exit 60 with verify result 1, or under
`-k` marks its exit 35 result as asking for a redial (`ITlsProviderWithHandBuiltRedial`), which
`TcpConnector` answers by dialling again and handshaking with that host on a `HandBuiltTlsProvider`,
as it does for the rest of the run (ADR-1452, ADR-1459, BL-6063, BL-6066). Both load `--cert` through
`ClientCertificateLoader.Load`. Per ADR-0193 `ServerCertificateVerification.Judge` also checks
`--pinnedpubkey` (`TlsClientOptions.PinnedPublicKey`) once the certificate is accepted, `-k` included,
except in the Schannel build with `--cacert`, which judges the pin first (ADR-0504, BL-2270):
`PinnedPublicKey` matches `sha256//` hashes or a PEM or DER key file as curl's `Curl_pin_peer_pubkey`
does, and a mismatch is exit 90 in both providers. Per ADR-0336 (BL-877) `Judge` also records on
`PeerVerification` the server key's `sha256//` hash for a hash pin, which a completed handshake
carries as `TlsHandshakeEvent.PinnedPublicKeyHash` (`-v`'s ` public key hash:` line) and a refusal
reports through `ReportPinnedPublicKeyRefusal`: the mismatch line, twice in the Schannel build and
once in the OpenSSL build, after the failed handshake event carrying the hash line. Per ADR-0363 (BL-1149) a failed handshake is
reported as a `TlsHandshakeEvent` with `Failed` set (`ReportFailedHandshake` in each provider), which
then carries the hash line: always in the Schannel build, whose `-v` prints its ALPN offer before
any failure, and in the OpenSSL build (ADR-0371, BL-1178) in `SslStreamTlsProvider` before every
failure, with the version, suite and ALPN answer kept from the certificate callback when the
certificate or pin was refused (`-v` prints the certificate details first) and nothing negotiated
otherwise (only the ALPN offer, exit 35), and in `HandBuiltTlsProvider` before every handshake
failure too (ADR-0387, BL-1202), from the version, suite and ALPN protocol `Curl.Tls` hands the verifier in `ServerCertificateChain`
(`HandBuiltHandshake.NegotiatedBy`). Per ADR-0197 the OpenSSL build, unless `-k`,
reads `--crlfile` (`TlsClientOptions.CertificateRevocationListFile`) in `ReadTrustAnchors` through
`CertificateRevocationListFile` (exit 82 through `CertificateRevocationListFileException` and
`TrustAnchorsUnusable`) and `Judge` checks every chain certificate against a list from its issuer,
decoded and signature-checked by `CertificateRevocationList`, exit 60 with OpenSSL's verify result;
the Schannel build ignores `--crlfile`. Per ADR-1484 (BL-6105, STD-233) those lists also look up,
per certificate, the `<issuer hash>.r<n>` files of the `--capath` directories, and of the lists from
one issuer the valid one with the newest `thisUpdate` is used. The hand-built path's other exit 35 texts are
`TlsFailureMessages.SchannelHandBuiltHandshakeFailure` and `OpenSslHandBuiltHandshakeFailure`. Per ADR-1672 (BL-6911)
the OpenSSL one words a failure the client found itself by OpenSSL's own error (`wrong version number` for a record of
another major version, `unexpected message`, `length mismatch`; `unsolicited extension` for a staple or extension not asked for, and the
ASN.1 error `DerFramingError` names for a staple that is no `OCSPResponse`, ADR-1895; `excessive message size` and
`cert length mismatch`, ADR-1898; the reason for each `TlsReadFault`, ADR-1967 and ADR-1982), and its trace holds the alert the client sent of its own in
place of its record header (`HoldAlertOfItsOwn`), reports the cipher selection ahead of the ALPN offer
(`ReportAlpnOffer`) and traces the `decode_error` alert for a transport that closed, wherever it did, and for one that ends without `close_notify` after the
handshake. It sets `AppliesOpenSslRecordRules` in the OpenSSL build, so that the client passes over a few warnings and empty
records and names the fault of the one it refuses (ADR-1997).
Its tests run it against a server-side `SslStream` over `Fakes/InMemoryDuplexStream`, TLS 1.3
excluded on macOS, and compare each failure with `SslStreamTlsProvider`'s.
Per ADR-1052 (BL-4249) both providers implement `ITlsProvider.VerifyServerCertificateChain` through
`ServerCertificateVerification.VerifyChain`, which reads the trust anchors and judges a chain with
`HandBuiltCertificateVerifier` apart from any handshake, so an extension running its own handshake
(DTLS) gets the handshake's exit 60, 77 or 90 and message; no stapled OCSP response is checked there.

This is the one project allowed to construct a `Socket`, and only inside a transport
type: `TcpDialer` (behind `ITcpDialer`) and `TcpConnectionListener` with its
`TcpPendingConnection` (behind `IConnectionListener`) are the only types that construct a TCP
`Socket` or a `NetworkStream` (`TcpDialer` also connects the Unix domain socket, BL-507; off Windows it binds a TCP socket to any
address and port before connecting, so a failed connect has a local end for its `-v` line, BL-7355, ADR-1985), and `UdpDatagramChannel` (opened by
`UdpDatagramConnector`, behind `IDatagramConnector`, and by `DnsSocketOpener`) the only one that constructs a
UDP `Socket`; `DnsSocketOpener` (behind `IDnsSocketOpener`) also constructs the TCP `Socket` and
`NetworkStream` a truncated DNS reply is asked again over. `SslStreamTlsProvider` (behind `ITlsProvider`, configured by
`TlsClientOptions`) and `KerberosKdcProxyTlsClient` (below) are the only types that construct an `SslStream`; the provider runs the
handshake over the plaintext `IConnection` through the internal `ConnectionStream`
adapter and returns an `SslStreamConnection`. After the handshake `ConnectionStream` ends each read at a TLS record's end
(`TlsRecordBoundaryFinder`) and holds what came after it; `SslStreamConnection` goes through the held records itself, so plaintext before a
record that fails is returned and the next read throws the failure (ADR-1719, BL-7001). With `--cacert` (`TlsClientOptions.CaCertificateFile`)
it trusts only the certificates in that PEM file, which the Schannel build reads through
`SchannelCaCertificateFile` as curl's `schannel_verify.c` walks it, a `CERTIFICATE` block without
its end line or yielding no certificate refusing the whole file with exit 77 through
`SchannelCaCertificateFileException` (ADR-1396, BL-5884); there the Schannel build also checks
revocation below the root unless `TlsClientOptions.SkipRevocationCheck` (`--ssl-no-revoke`)
is set, and names the first of a certificate out of date, an incomplete chain, an untrusted
root and an unknown revocation status (ADR-0321, BL-368). There too the Schannel build accepts
a certificate with no DNS subjectAltName whose CN matches the host, as `SchannelCommonNameCheck`
matches it the way curl's `Curl_cert_hostcheck` does (ADR-0103, BL-415); a trailing dot is ignored on the host, not on the certificate's name (curl 8.24.0). The OpenSSL build never reads the CN: a host name needs a DNS subjectAltName, an IP address an iPAddress one (`OpenSslCommonNameRefusal`, ADR-1641, BL-6745). Against the system store a
certificate that is only out of date is exit 35 with `SEC_E_CERT_EXPIRED`. Per ADR-0009 it behaves like the curl
build the platform usually runs, the Schannel build on Windows and the OpenSSL build
elsewhere; its internal constructor names the build so tests pin both on any platform.
The builds differ in message text, in which `--cacert` files are exit 77, and in `--capath`
(`TlsClientOptions.CaCertificateDirectory`): the OpenSSL build trusts the certificates of its `<subject hash>.<n>` files, as OpenSSL's hashed directory lookup reads them (`OpenSslSubjectNameHash`, ADR-0836, CGR-111), beside `--cacert` or else beside its built-in bundle
file and never the system store (`DefaultCaBundleFile`, ADR-1869), and of a directory only the names that file or an earlier directory does not hold (`OpenSslCaFile.FollowedBy`, ADR-1917), the
Schannel build ignores it and reports its one warning, unwrapped, in `SslStreamTlsProvider.Warnings`
for the console to print wrapped at the terminal width (two lines at curl's default 79 columns).
The OpenSSL build also reads `X509 CERTIFICATE` and `TRUSTED CERTIFICATE` blocks of a `--cacert` file and of `--capath` hashed files (`OpenSslCaFile`, ADR-1351, ADR-1363, ADR-1380), trust settings from a `--cacert` file's `TRUSTED CERTIFICATE` blocks only and from any of a `--capath` file's certificate blocks:
when the settings of the lowest listed certificate above the server's own (else the server's own) refuse
server authentication, the first copy of a certificate winning, the `--cacert` file before the directories, the chain is exit 60 `certificate rejected (28)`, unless the leaf does not carry the target's host name or address, which is reported first, with verify result 1 (ADR-1372) unless the build verifies the chain inside the handshake, where the chain's refusal outranks the name (ADR-1666);
over QUIC beside the Windows stores, a rejected `--capath` certificate that is the root of a system store chain built without fault is not refused. With `--cert` (`TlsClientOptions.ClientCertificate`, split into
file and passphrase by `ClientCertificateArgument` as curl splits it) it presents a client
certificate that `ClientCertificateLoader` loads: PKCS#12 in the Schannel build, PEM with
`--key` (`TlsClientOptions.PrivateKey`) in the OpenSSL build, where the other certificates of a PEM or
PKCS#12 file are kept beside it (`ClientCertificateWithChain`) and sent after it (ADR-1676). `HandBuiltPrivateKeyReader` reads the key of an Ed25519, Ed448, ML-DSA (ADR-0301) or `id-RSASSA-PSS` (ADR-1865) certificate, which
a `HandBuiltKeyCertificate` carries to the hand-built client. In a PKCS#12 file `Pkcs12FirstPrivateKey` finds that key, the BCL having
checked the MAC and given the certificates; `EncryptedPrivateKeyInfoDecryption` decrypts it, PBES2 or PKCS#12's own triple DES (ADR-1891). A PKCS#12 file with no certificate of its private key is exit 58, and so, where
`ClientCertificateLibrary` says to match OpenSSL, is one `Pkcs12EncryptionSchemes` finds under a scheme OpenSSL's default provider does not have, such as RC2, RC4 or single DES (ADR-1893). Whatever its cipher, `Pkcs12Decryption` decrypts the file and checks that each key is one before the BCL gets it, because Windows' own import ends the process for some keys that do not decrypt (ADR-1933); so ciphers the BCL does not have are read too - Camellia, ARIA, SM4, or AES in a mode other than CBC, the ciphers of `Pbes2Cipher` (ADR-1915) - except in the Schannel build over TCP, which refuses them as Windows does, and there every usable key is kept, where OpenSSL and LibreSSL read the first alone. Over HTTP/3 the Windows build judges the file as LibreSSL does: it needs a MAC, refuses ARIA, CTR mode and key wrap, and reads the legacy schemes too, through `LegacyPasswordEncryption` and `Pbes2Cipher` (ADR-1932). A key in a nested SafeContents bag is read by OpenSSL's and LibreSSL's paths and not by Windows', a certificate left without its key is exit 58, the MAC's iterations have no limit, `Pkcs12MacCheck` checks the MAC of a passphrase holding a surrogate pair (the BCL refuses it; LibreSSL's path does too), and the key goes in the user's key set (ADR-1974). OpenSSL's and LibreSSL's paths take a certificate only when the key signs for it, and `Pkcs12RsaKeyParts` recomputes a wrong part of an RSA key from the others (ADR-1974); `Pkcs12EcKeyCurve` names the curve of an EC key that spells out prime256v1, secp384r1 or secp521r1 (ADR-1988). On Windows `Pkcs12DsaPrivateValue` writes a DSA private value as long as q, because Windows' import misreads a shorter one; a key the import then refuses is exit 58 naming the system error, never a wrong passphrase (BL-7573). In the Schannel build a cipher Windows' import lacks - PBES1, or PBES2 with anything but AES-CBC - is `Failed to import cert file` with the error that import gives (ADR-1975). There `Pkcs12Pbmac1` checks a MAC that is PBMAC1, which the BCL refuses, and the BCL then reads the file without it (ADR-1912). Per ADR-1735 (BL-7064)
`PemClientCertificateChain` reads that PEM block by block, so one malformed block is exit 58 with OpenSSL's error for it, and
`ClientCertificateIssuer` adds to a certificate that stands alone the issuer that `--cacert`, `--capath` or the default trust store lists
(`ServerCertificateVerification.WithIssuer`, for TCP and QUIC alike; BL-7118). Per ADR-0066 the Schannel build
first reads the value as a store path (`CurrentUser\MY\<thumbprint>`, parsed by
`ClientCertificateStorePath`) and finds the certificate in the store `IClientCertificateStore`
opens (`SystemClientCertificateStore`, through `X509Store`, in production; a fake in tests). A certificate that does not
load is exit 58; an encrypted PKCS #8 `--key` is decrypted by hand, under the ciphers of the library matched (`EncryptedPrivateKeyInfoDecryption.DecryptAs`, ADR-1934); in the OpenSSL build a key that does not load is exit 43, as curl reports
it, and one of another type than the certificate's exit 58 (`ClientPrivateKeyAlgorithm`, ADR-1892). Over HTTP/3 the Windows build refuses a certificate whose key LibreSSL has no type for (`LibreSslClientCertificateKeyType`, ADR-1914). `--ciphers` and `--tls13-ciphers` (`TlsClientOptions.Ciphers`, `Tls13Ciphers`) follow
ADR-0011: the Schannel build reads `--ciphers` as ALG_IDs through `SchannelAlgorithmList` (ADR-0896: an entry naming none is exit 59, a list Schannel accepts none of exit 35, and a list stops the range at TLS 1.2) and ignores `--tls13-ciphers`;
the OpenSSL build turns both into one `CipherSuitesPolicy` through `OpenSslCipherSuites`,
the hand-written OpenSSL-name table in OpenSSL's `ALL` order, `--ciphers` expanded as an OpenSSL
cipher string by `OpenSslCipherString` (ADR-0817; the suites, groups and signature schemes below its `@SECLEVEL=` are not offered, `OfferedSecurityLevel`, ADR-1783; level 0 adds the SHA-1 schemes, ADR-1797), and a list left with no suite is exit 59.
Per ADR-1879 (BL-7301) `OpenSslSystemPolicy` reads the `system_default` section of `OPENSSL_CONF` or the system's `openssl.cnf` through
`OpenSslConfigurationFile`, once per process and in the OpenSSL build alone: its security level, suites, groups and signature algorithms
(`TlsClientOptions.SystemPolicy`) hold wherever no option replaces them, and are part of the TLS session key. With neither option, Linux still sets a policy, of OpenSSL's
default suites (`OffersOpenSslDefaultSuites`, ADR-1802), because .NET's own list there is shorter; macOS and Windows keep the platform's list. On
Windows `CipherSuitesPolicy` cannot be constructed, so there the OpenSSL build (reached
only from tests) reports exit 59 instead of throwing. The provider builds the policy through
`ICipherSuitesPolicyFactory` (`CipherSuitesPolicyFactory.ForThisPlatform` in production, whose
`[UnsupportedOSPlatformGuard]` property satisfies CA1416) and runs the handshake through its
`AuthenticateSslStreamAsClientAsync` step; both are internal `init` seams, so the tests follow
the policy into `SslClientAuthenticationOptions` on Windows too (BL-268).
Per ADR-0138 (BL-502) the handshake offers every TLS version from `TlsClientOptions.MinimumVersion`
to `MaximumVersion` (`TlsVersion`; `--tlsv1.x`, `--tls-max`), as `TlsVersionRange` computes it,
the one place here that names the obsolete TLS 1.0 and 1.1 members; with neither set, or only a
TLS 1.3 ceiling, it offers TLS 1.2 and 1.3, never the system default (ADR-0886, CGR-004); a minimum above the ceiling
throws, since the parser refuses it. With a ceiling of TLS 1.0 or 1.1 the Schannel build reports
any security status as `failed to receive handshake`, as curl's did in every measured case.
Per ADR-0364 (BL-1152) the hand-built OpenSSL build refuses such a ceiling before any hello, as
OpenSSL 3's security level does: the trust event, a `protocol_version` alert record
(`ProtocolVersionAlertRecord`) and exit 35 with `TlsFailureMessages.OpenSslNoProtocolsAvailable`, unless `--ciphers` ends at `@SECLEVEL=0` (ADR-0941, BL-3879);
per ADR-0827 (BL-3623) it raises a TLS 1.0 or 1.1 minimum under a later ceiling to TLS 1.2
(`WithSecurityLevelMinimum`) unless `--ciphers` ends at `@SECLEVEL=0`;
and below a TLS 1.3 ceiling the Schannel build's hello is in a record of the ceiling's version
(`ClientHelloProfile.Tls12RecordVersionIsTheCeiling`), OpenSSL's in a TLS 1.0 one.
The messages for its exit 35, exit 43, exit 58, exit 59, exit 60 and exit 77 live in
`TlsFailureMessages` and nowhere else; the `More details here` block after an exit 60 is
the console's to print. In the OpenSSL build a server's `certificate_expired` alert that ends the handshake is exit 60 and its `certificate_required` alert exit 98 with `TLS cert problem:`, on both clients: `TlsFailureMessages` tells them apart by OpenSSL's reason code (ADR-1711). Only `RevocationListDownload` constructs an `HttpClient`, to fetch a certificate revocation list from a CRL distribution point (ADR-1294) or an OCSP response. Below a non-self-signed `--cacert` or `--proxy-cacert` anchor each certificate is asked about by OCSP first (`ServerCertificateVerification.AnchorOcsp.cs`, an RFC 6960 GET checked by `OcspStapleVerifier`) and looked up in its CRL only when no responder says good or revoked (ADR-1355, BL-5877).

`TcpConnector` dials a host's or proxy's addresses through `AddressFamilyRace` (ADR-0254): the
first address's family in turn, the other family beside it once `happyEyeballsTimeout`
(`--happy-eyeballs-timeout-ms`, 200 ms by default) has passed on its `TimeProvider` or the first
family has failed on every address; the first connection wins and the rest are cancelled or closed.
Per ADR-0903 (BL-3833) a target with a `SocketOpener` (`ITcpSocketOpener`) is raced through
`SocketOpenerTcpDialer`, which asks it before each attempt to proceed, refuse (a `SocketException`, no
socket), use a supplied handle (adopted unowned by `TcpDialer.DialSuppliedSocketAsync`) or use a supplied
connection (`TcpSocketOpenDecision.SuppliedConnection`, an in-memory socket the application's number stands for,
returned as the attempt's connection with no dial and local end point `0.0.0.0:0`, ADR-1652), and tells it
`SocketClosed` when an opened attempt fails, or connects after another has won and is closed (BL-7216).
When the opener has a `CreatedSocketTaker`, `TcpConnector` dials through `ITcpDialer.GivingSocketsTo`: `TcpDialer` then
hands each connected socket's handle over and reads and writes it through an `UnownedSocketStream`, which neither shuts
it down nor closes it (ADR-1836).
Every attempt is dialled through `ResetOnAcceptTcpDialer` (BL-7388, ADR-1978): a connect that ends with `ConnectionReset`
(Linux, a server that accepts and resets at once) gives a `ResetOnAcceptConnection`, whose reads fail with the reset, as does
the write that opens a TLS handshake; other writes are taken. A refused connect stays a failed one.

`TcpConnector` fills `ConnectResult.Timings` and `LocalEndPoint` per ADR-0030: it takes
`Started`, `NameResolved` and `Connected` from its `TimeProvider`, the local end point from
the `DialedTcpConnection` that `ITcpDialer` returns, and `TlsHandshakeCompleted` from the
timings `SslStreamTlsProvider` reports on its own `TimeProvider`. Per ADR-0054 the provider
also reports `ConnectResult.PeerCertificates`, the DER of every certificate the server sent
(its own first, then the validation callback's `ChainPolicy.ExtraStore` in the order sent),
and `TcpConnector` passes them on. A failed handshake carries them too in the OpenSSL build when the
`refusal is made after the handshake (host name, pinned public key, `--cert-status`; ADR-1713).
Per ADR-0085's BL-404 amendment a successful handshake is
also reported as a `TlsHandshakeEvent` through the provider's four-argument overload
(`IHandshakeReportingTlsProvider`), to which `TcpConnector` passes the target's `Events`; the
event's `CertificateVerifyResult` is OpenSSL's `X509_V_` code as `OpenSslVerifyResult` maps it.
Per ADR-0282 (BL-661) the OpenSSL build also reports that code through
`ITransferEvents.ReportCertificateVerifyResult` once the certificate was judged, the handshake
failing or not (`PeerVerification.ReportVerifyResult`), `1` for a host name refused without `-k`,
and `1` from the hand-built client for a handshake that failed before the certificate was judged
or sent an alert in place of its ClientHello (STD-434, BL-6691);
the Schannel build reports none. A trust error beats a date error in `OfChainStatus`.
Per BL-452 the provider reports a `TlsTrustEvent` before each handshake, once the cipher suites
and client certificate are ready (`-k`, the `--cacert` file or else the first of
`ServerCertificateVerification.ConfigureCaBundleCandidates` that exists, or the first of them when none does
(`NamedCaBundle`, BL-7296; it is named, and verification reads the system store), and `--capath` or else `/etc/ssl/certs`, which the OpenSSL
build names beside `--cacert` too (ADR-1796)) and trusts there (`DefaultDirectoryBesideTheCaFile`, ADR-1866), sets the
event's `VerifiedHostName` (the host without IPv6 brackets, `null` with `-k`) and `IsProxy`;
`TcpConnector` reports the HTTPS proxy's handshake, and a forward proxy's, with `IsProxy` set
through `IHandshakeReportingTlsProvider`'s `isProxy` argument. Per ADR-0305 (BL-1088) a `--cert`
that does not load still reports the trust first in the Schannel build, with `TargetsIpAddress`
`false` (curl writes no SNI line), through `ReportTrustBeforeClientCertificateFailure`, in both
providers; the OpenSSL build reports none. `SslStream` exposes no TLS
records, so no `TlsMessageEvent` is reported, with one exception (ADR-0309, BL-1089): in the Schannel
build after a TLS 1.3 handshake, `ConnectionStream.TicketRecords` (a `SessionTicketRecordDetector`)
follows the record boundaries read, and at the first read returning plaintext `SslStreamConnection`
reports each leading record no application data accounts for as a received `NewSessionTicket`, so
`-v` writes curl's `schannel:` renegotiation lines. Per ADR-0124 the origin handshake of an `https://`
transfer offers `http/1.1` through ALPN (`TcpConnector.ApplicationProtocolsFor`), none under `--no-alpn`
(`TlsClientOptions.UseAlpn`); the Schannel build under `--ssl-revoke-best-effort`
(`TlsClientOptions.RevocationCheckBestEffort`) accepts a `--cacert` chain whose only faults are an
unknown or offline revocation status; and `TcpDialer` sets `TCP_NODELAY` and `SO_KEEPALIVE` from
`TcpSocketOptions` (`--no-tcp-nodelay`, `--no-keepalive`), with the keepalive idle time, interval and probe
count from `--keepalive-time` and `--keepalive-cnt` (`TcpSocketOptions.FromCommandLine`), in `ApplySocketOptions`,
which unit tests measure; a timer the platform refuses is skipped, as libcurl skips it. Per ADR-0316 (BL-646) it also sets `--ip-tos` as `IP_TOS` or `IPV6_TCLASS` and `--vlan-priority` as `SO_PRIORITY` (Linux only), raw in each system's numbers, as `QualityOfServiceSocketOptions.For` lists them. Per ADR-0317 (BL-647) `--tcp-fastopen` adds the Fast Open option `FastOpenSocketOption.For` lists (Windows, Linux, macOS), and `--mptcp` opens the socket with protocol 262 (`TcpSocketOptions.SocketProtocol`); where the system refuses that socket, `AddressFamilyRace` asks `ITcpDialer.FailureToOpenSocket` first and writes curl's `failed to open socket` lines (`SocketOpenFailedLines`) in place of `Trying`, ending in exit 7.
Per ADR-0100 it also reports curl's `-v` connect lines on the target's `Events`: `Trying` before
each dial, `connect to ... failed: <reason>` after each failed one (the reason from
`ConnectFailureReason`), the exit 7 message, and `ReportConnectionOpened` once any tunnel and
TLS handshake are done, numbering its connections from `0` in `ConnectResult.ConnectionNumber`.
Per ADR-0109 a connect that fails after its options parse takes the next number too, through
`NumberedConnectFailure`, as curl 8.21.0 numbers the connection it tried.
`ReportResolveAsync`, which `PoolingConnector.ReportResolveAsync` forwards to, resolves a name
through that cache and writes the resolve lines below without dialling, for a TFTP transfer's
SOCKS proxy (ADR-1498, BL-6136).
Per ADR-0113 it keeps curl's DNS cache, a `DnsCache` it is given (one per run, shared by every `--next` option group, BL-1053) or one of its own: a host and port it
resolved before, or one a `--resolve` entry answers, is answered without `IDnsResolver` and
reported as `Hostname H was found in DNS cache` before `Trying`. Per ADR-0114 every answer is
then reported as `Host H:P was resolved.`, `IPv6: ...` and `IPv4: ...`, naming the host as
cached (none for an IP address), and `LoadResolveEntries` loads the `--resolve` entries
(`ResolveOverrides.Entries`, as `ResolveEntry`) into the cache with curl's `Added H:P:A to DNS
cache` lines at a transfer's start; until a transfer calls it, the first connect loads them.
Per ADR-0499 (BL-2262) a look-up through `DnsServerResolver` that answered no address (exit 43 aside) is
cached as a negative entry, as curl 8.22.0's c-ares build caches it, so later connects to that host and
port fail with `Negative DNS entry` and exit 6 without asking again. Per ADR-1505 (BL-6153) the system resolver's
is kept from the second such look-up of a host and port (`DnsCache.CountFailedLookUp`), so the third connect says
so, as curl 8.22.0's threaded resolver build does. Per
ADR-1512 (BL-6160) a `DohDnsResolver` look-up is kept at once when the server answered every address query with
NXDOMAIN or no address (`DnsLookupFailure.DohNoAddress`), and not when any query ended otherwise.
Per ADR-1516 (BL-6161) every other resolve that fails writes the same `-v` lines as a direct connect's:
a tunnelling or SOCKS proxy (`ResolveProxyAsync`, naming `proxy`), a SOCKS4 or SOCKS5 destination
(`ResolveForSocksAsync`, after which the handshake writes no line of its own; an answer with no IPv4
address is unresolved to SOCKS4), and a CONNECT-UDP proxy or QUIC destination when no TCP attempt
takes part in the transfer (`QuicResolveFailureEvents`: `--http3-only`; under `--http3` the TCP
attempt writes them). Where `DnsFilterTraceEvents` brackets a proxy's failed resolve, its `[DNS]`
lines say exit 5, not 6 (BL-6168). A proxy typed in Unicode is named by its punycode form in those
lines and the exit 5 message (`ReportNotResolved` through `ConnectToMappings.IdnForm`, BL-6801).
Per ADR-0117 (BL-510) each `ConnectAsync` runs its resolve, dials, tunnel and TLS handshakes under
one limit, the constructor's `connectTimeout` (`CurlComposition.ConnectTimeoutOf`: `--connect-timeout`,
or a smaller `-m`), else `DefaultConnectTimeout` (300 s), on its `TimeProvider`; when it passes the
connect fails with exit 28 and `Connection timeout after N ms` (curl 8.24.0; `Connection timed out after N milliseconds`
when `IsConnectLimitMaxTime` says the limit is the smaller `-m`, BL-6808), N from the connect's
start and never below the limit, also reported as a `-v` line. It is that failure too when a
cancellation arrives with at most a quarter of the limit, 500 ms at most, still to run, as a
smaller `-m`'s does, its clock having started earlier, or when the limit's own timer fired before
the clock read the limit (ADR-1457, BL-6039); an earlier cancellation escapes. A CONNECT-UDP proxy tunnel and a
QUIC handshake (`QuicDialer`, under its connect timeout) end by the same rule (BL-6072). Per ADR-0286 (BL-797) `ForFtpDataConnections()` gives a view of
the same connector (DNS cache, numbering, every setting) whose connects run under the longest
timer delay instead (the FTP handler applies `--connect-timeout` by cancelling, ADR-1738), FTP's passive data connector. A target with `ConnectTarget.ConnectToMatch`, as FTP's data connection has, is mapped by the control connection's host and port it names, takes a matching `--connect-to` entry's host and always keeps its own port (BL-1976, BL-2042, BL-7468); `PoolingConnector.Over(inner)` gives a pooling
connector over the same cache and configuration that opens through `inner` and takes no connection number: what it opens carries `-1`, as curl numbers no FTP data connection (BL-7312). A dial whose
last attempt failed with `SocketError.TimedOut` is exit 28 with the usual `Failed to connect to`
message, as curl 8.21.0 ends a dial the system gave up on. Tests stall through `Fakes/StallingTcpDialer`,
`StallingTlsProvider` and `StallingConnection` and fire the limit with `ManualTimeProvider.Advance`.
Per ADR-0143 (BL-500) `TcpConnector` and `UdpDatagramConnector` take the `-4`/`-6` choice as an
`AddressFamily` (`Unspecified` for either): `AddressFamilyFilter` keeps a name's addresses of that
family only, and leaves an IP address literal alone on every platform, as curl 8.24.0 does (BL-7501, ADR-0143). A name left with none is
exit 6 (exit 5 for a proxy). A looked-up answer is cached and reported with the one family;
`localhost` and `--resolve` entries are reported whole, and an entry left empty is reported as
`Negative DNS entry`.

`TcpConnector` tunnels through `ConnectTarget.Proxy` when it is an HTTP proxy
(`ProxyKind.Http`, `Http10`) per ADR-0023: `HttpProxyTunnel` writes curl 8.21.0's CONNECT
request (its `User-Agent`, credential encoding and `--proxy-header` values from `HttpProxyTunnelOptions`, ADR-0077) and reads
the reply one byte at a time, so the tunnel's bytes stay on the connection; TLS then runs
over the tunnel for an https target. Per ADR-0186 (BL-602) the CONNECT's `Proxy-Authorization`
comes from `HttpProxyTunnelOptions.ProxyAuthenticator` (`PreemptiveBasicProxyAuthenticator`
when none is given) for `ProxyAuthSchemes`: asked first with no challenge, and after a `407` to a
CONNECT that sent none with its `Proxy-Authenticate` values, the answer sent on the same
connection after the `Content-Length` body unless the reply closes it or is chunked, else on a
newly dialled one; a `Content-Length` body cut short on the same connection is exit 56 `Proxy CONNECT aborted`, and an empty answer sends the CONNECT once more with no `Proxy-Authorization` (ADR-1793). A `407` to a CONNECT that sent a credential goes on through `ContinueAuthorizationAsync`, which only NTLM (Type 3 for the Type 2) and Negotiate (the next token) answer (ADR-0270, BL-604); a Basic or Digest one is answered afresh with whichever of the two the `407` offers, as often as the proxy changes, unless the `407` draws `authproblem` (BL-7549); otherwise it is exit 7, or the authenticator's exit code (94) when it fails. A `407` offering Negotiate to a CONNECT that sent a Negotiate token is stepped while its head is read (`StepProxyNegotiateAsync`): a bare challenge or a token the context cannot take writes `Negotiate failed after a token was sent, closing connection` after the `Proxy-Authenticate` line, after the context's own line, reads none of the body and fails as an authentication problem (ADR-1707, BL-6998). A `407` nothing answers is given up on at once, its body unread, when it draws curl's `authproblem`
(`DrawsAuthenticationProblem`: Basic or Digest sent and offered again, Digest offered without `stale=true` once the tunnel answered with Digest, whatever it sent last (`TunnelRequest.HoldsDigestNonce`), or NTLM sent and a bare `NTLM` offered); the body of any other is read first,
so one that keeps arriving ends with the timeout's exit 28 and a cut or malformed one is exit 56 (`GiveUpOnUnanswered407Async`, ADR-1718, BL-7003). A proxy that closes inside a `407` to a CONNECT that carried a `Proxy-Authorization` line, one that leaves a scheme curl knows, is a refusal like any other, not exit 56 (`ProxyConnectClosure`, ADR-1977), and a cut head keeps its status and its ended lines. Per BL-863 each
CONNECT reports curl 8.21.0's `-v` lines on the target's `Events` through `ConnectTunnelVerboseLines`:
`Proxy auth using <scheme> with user '<user>'` when a scheme is picked (Digest or Negotiate before the first
`--proxy-digest` or `--proxy-negotiate` CONNECT too), `Establishing HTTP proxy tunnel to <host>:<port>`, the request head
(`ReportRequestHeader`), each reply line (`ReportResponseHeader`) with `<scheme> authentication
problem, ignoring.` after a `407`'s `Proxy-Authenticate` line refusing a sent Basic or Digest value,
and `Connect me again please` before a redial. When that redial fails before a CONNECT is sent, the failed result carries the
`407`'s challenges as `ProxyRefusingChallenges` with no `ProxyAuthorizationSent`, so the handle's next transfer answers them
(BL-7641). That result also carries the `407`'s status, header lines and head bytes, with `IsTcpConnectedBeforeFailure`
set, so `-w` prints curl 8.24.0's `http_connect`, `num_headers`, `size_header` and `num_connects` (BL-7644). Per ADR-0342 (BL-964) a `2xx` reply is followed by
`CONNECT phase completed for HTTP proxy` and `CONNECT tunnel established, response <code>` (curl 8.24.0 writes no `allocate connect buffer` line in
either build, BL-6907). `--connect-timeout` passing while a CONNECT reply is awaited is `Proxy CONNECT aborted due to timeout`, and during a SOCKS handshake `Connection timed out after N milliseconds` (ADR-1793). Through a SOCKS proxy (`Socks4`, `Socks4a`, `Socks5`,
`Socks5Hostname`) `SocksProxyTunnel` runs curl 8.21.0's handshake, measured byte for byte
(BL-213): `Socks4Handshake` resolves the target locally and sends its first IPv4 address,
SOCKS4a sends the host as written; `Socks5Handshake` offers no authentication and GSSAPI (and
user name and password with a credential), resolves locally for SOCKS5 and sends the name for
SOCKS5h. SOCKS5's local resolve runs once the greeting is sent and before the proxy's answer is
read, so a name that does not resolve is exit 6 even through a proxy that never answers, as curl
8.24.0 (BL-7272). Every read takes exactly the reply's bytes, so the tunnel's bytes stay on the
connection, except that SOCKS5's CONNECT reply is read ten bytes first, as curl reads it, and one cut short or unreadable is followed by `cannot complete SOCKS5 connection to <host>. (0)` (ADR-1793). A refused or cut-short handshake is exit 97 with curl's message. ADR-0084 records
these choices (first address, literals, UTF-8, disposal). Per ADR-0276 (BL-615) `TcpConnector`
takes optional `Socks5AuthenticationOptions` (`--socks5-basic`, `--socks5-gssapi`, and the
GSS-API service, NEC mode, delegation and `ISecurityContextFactory`): the greeting offers only
the methods allowed and a proxy picking another fails with curl's message, and a proxy picking
GSSAPI gets `Socks5GssapiNegotiation`, RFC 1961's Kerberos token exchange and its protection-level
message offering none, in the platform build's texts (`Socks5GssapiFailureText`). Tests script
the context with `Fakes/ScriptedSecurityContextFactory`. Through an HTTPS proxy (`Https`, BL-266) TLS runs to the proxy host first, then the same CONNECT
over it, then TLS to the target inside that; each handshake failure is the TLS provider's result.
The handshake to the proxy runs through the proxy's `ITlsProvider` (the `--proxy-*` TLS options,
ADR-0095), and so does the handshake to an HTTPS forward proxy (`ConnectTarget.IsForwardProxy`
with `UseTls`), which curl 8.21.0 verifies with `--proxy-insecure` and never `-k` (measured, BL-441).
Per ADR-0273 (BL-614) `TcpConnector` takes an optional `preProxy` (`--preproxy`, a SOCKS proxy):
an `Http`, `Http10` or `Https` proxy, and a forward-proxy target, are then reached through it -
the pre-proxy resolved (exit 5 names it) and dialled (exit 7 names the HTTP proxy `over proxy`
the pre-proxy), its SOCKS handshake opened to the HTTP proxy, and the CONNECT, proxy TLS or
forwarded request run inside. A SOCKS `ConnectTarget.Proxy` and a direct target never use it.
Per BL-616 `TcpConnector` takes an optional `HaproxyProtocolHeader` (`--haproxy-protocol`,
`--haproxy-clientip`) and writes its PROXY protocol v1 line first on every new connection, once any
tunnel is open and before the target's TLS handshake, from the socket's own ends (the proxy's through
a proxy): `PROXY TCP4|TCP6 <local> <remote> <local port> <remote port>`, the client IP verbatim for both
addresses (`TCP4` only for a strict dotted quad), `PROXY UNKNOWN` over a Unix domain socket, all
measured against curl 8.21.0.

`TcpConnector` applies `--resolve` through `ResolveOverrides` and `--connect-to` through
`ConnectToMappings`, both built from the verbatim option values and parsed as curl 8.21.0
parses them (measured; BL-214). The first `--connect-to` mapping matching the URL's host
and port gives the `ConnectDestination` that is resolved, dialled and named in the CONNECT
request; TLS still verifies the URL's host. A `--resolve` entry for the host and port being
resolved, the proxy's included, answers in place of `IDnsResolver`. An entry or a matching
mapping that does not parse fails the connect with exit 49 and curl's message. Per ADR-0325
(BL-878) a target's `AltSvcRoute` (`--alt-svc`) is dialled the same way when no mapping matched,
after curl's `Alt-svc connecting from [h1]H:P to [h1]H2:P2` line, and `ConnectionPoolKey` keys on
the alternative too.

`SystemDnsResolver` reports a host `Dns` refuses as over 255 characters as not resolved, so it
is exit 6 (exit 5 for a proxy) as in curl 8.21.0, which accepts hosts up to 65535 bytes, and
an address literal `Dns` refuses with `ArgumentException` (the any-address, host `0`) as itself,
so the dial fails with exit 7 as curl's does (BL-2084). It answers `localhost` and every name
under `.localhost` itself, `::1` then `127.0.0.1`, without asking `Dns` (`TcpConnector.IsLocalhost`,
test389, BL-2113). Per ADR-0908 (BL-3575) on Windows it resolves an IPv4 address in shorthand
(`Ipv4ShorthandAddress`: `127.1`, `0`, `2130706433`) to nothing, as the Schannel build does, and
`LocalBindingAddressChooser` hands such an `--interface` host to the resolver. Every
`Could not resolve host:` and `Could not resolve proxy:` message goes through `CurlErrorBuffer`,
which cuts it to 255 characters as curl's 256-byte error buffer does (ADR-0072).

`TcpConnectionListener` is FTP active mode's listener (ADR-0102, BL-456): it binds the
`ListenTarget` address on each port of its range in turn and listens on the first it can bind.
Every failure is exit 30 with curl 8.21.0's `lib/ftp.c` message: a port in use or not permitted
moves on to the next, and a range with no free port is `bind() failed, ran out of ports`
(measured); an address that is not local (`EADDRNOTAVAIL`) is
`bind(port=<port>) on non-local address failed: <reason>`, the `-v` line curl prints before it
binds again on the control connection's address, which the FTP handler tells apart and retries
on (ADR-0107, BL-464); any other bind error is `bind(port=<port>) failed: <reason>`, and a socket
that cannot be opened or put to listening is `socket failure: <reason>`, reached in tests through
the internal `OpenSocket` and `StartListening` seams.
`TcpPendingConnection.AcceptAsync` returns the accepted socket as a `StreamConnection`; a failed
accept is exit 10, `Error accept()ing server connect: <reason>`, as curl's `lib/cf-socket.c`
words it. Every `<reason>` is `ConnectFailureReason`'s. Every TCP connection reports
`IConnection.LocalEndPoint`: `StreamConnection` carries the socket's, and `SslStreamConnection`
and `PooledConnection` forward the one underneath, so FTP's `-P -` can announce the control
connection's own address.

`PoolingConnector` wraps another `IConnector` and keeps connections for reuse per ADR-0050.
Every connection it returns is a `PooledConnection`; one marked with `MarkReusable` goes back
to the pool on dispose, anything else closes. `ConnectionPoolKey` (with
`ConnectionPoolProxyKey`) is the key: `PoolScheme`, host ignoring case, port, TLS choice,
`IsForwardProxy` and tunnelling proxy, or the forward proxy (`ConnectTarget.ForwardProxy`, so `--next`
groups with different `-U` never share a plain proxy connection, CGR-083), with its credential by value; a target without `PoolScheme` is never pooled.
The pool holds at most five idle connections in total, closing the oldest with curl's
`Connection pool is full` and `shutting down connection #N` lines on the returning target's
`Events`, and drops one idle longer than 118 seconds on its `TimeProvider`. It numbers
connections from `0` (`ConnectResult.ConnectionNumber`), the inner connector's failures
included (ADR-0109), and returns a reused one with
`IsReused`, its original local end point and certificates, and no timings. A reused
connection is reported `with proxy` (`ConnectionReusedEvent.IsProxy`) when the target is a
forward proxy (`ConnectTarget.IsForwardProxy`) or tunnels through one, naming the proxy's host
and port for a tunnel, as curl 8.21.0 prints it (BL-360).

Per ADR-0285 (BL-754) the pool's state - idle and leased connections, negotiations, numbering and
clock - lives in a `ConnectionCache`. `new PoolingConnector(inner, timeProvider)` makes and owns
one, closed by its `DisposeAsync`; `new PoolingConnector(inner, cache, configuration)` shares a
given cache, which only its owner closes, and puts `configuration` into `ConnectionPoolKey`
(`Configuration`, compared with `Equals`), so connectors over one cache - the `--next` option groups
of one run - reuse each other's connections only when their configurations are equal.
Per ADR-1491 (BL-6115) the HTTP version options are no part of that: `PoolingConnector.ReusableHttpVersions`
(`Any` by default; `Over` keeps it) refuses an `http` or `https` TCP connection speaking a version outside it, idle
or shareable, a connection speaking HTTP/2 when it agreed `h2`, was opened by a connector allowing HTTP/2 alone over
cleartext straight to the origin (no proxy, no ALPN protocol; BL-6147), or holds a multiplexing session
(`PoolEntry.HttpVersionSpoken`).
The cache is also the run's `IConnectionNumbers`, which `PoolingConnector.ConnectionNumbers`
hands to `FileProtocolHandler`, so a `file://` transfer takes the next number in the same count
(ADR-0347, BL-977), as `NumberingDatagrams` does for a TFTP channel (ADR-0346).
A `--doh-url` connection takes its number through `NumberSubTransferConnection`, which first reserves one for the connection a `PoolingConnector` is opening in that flow (`ConnectionNumberReservation`, ADR-1463).
Per ADR-0604 (BL-2427) `ConnectionCache.CloseIdleAsync` closes the idle connections and leaves the
cache open, and `DnsCache.Clear` drops every entry, `--resolve` ones included: libcurl's
`CURLMNWC_CLEAR_CONNS` and `CURLMNWC_CLEAR_DNS`, which the engine's multi handle runs.
Per ADR-1677 (BL-6976) a connection Negotiate or NTLM authenticated goes only to a target of the same `RequestIdentity` (`PoolEntry.ServesIdentityOf`), and one Negotiate authenticated to its proxy only when `PoolingConnector.ProxyAuthSchemes` includes Negotiate; an authenticated match is taken before a plain one. A pooled connection whose kept protocol session the target refuses (`ConnectTarget.AcceptsKeptSession`, which the SMTP, IMAP and POP3 handlers set to refuse a session logged in as another user) is not reused either, so a new connection is opened and no `Reusing existing` line is written (STD-589).
Per BL-2468 (ADR-0605) `ConnectionCache.CloseIdleBeyondAsync(keep)` closes the oldest idle connections
until no more than `keep`, idle and in use, remain, never one in use: the multi handle's `CURLMOPT_MAXCONNECTS`.
Per BL-2730 `PoolingConnector.MaximumConnectionLifetime` (`CURLOPT_MAXLIFETIME_CONN`, 24 hours by default, zero for no limit; `Over` keeps it, and `EngineComposition.CreatePoolingConnector` sets it from `EasyNetworkOptions.MaxConnectionLifetime`) retires an idle connection opened longer ago (`PoolEntry.OpenedAt`): it is closed with `shutting down connection #N` and the next idle one tried, as curl's connection cache does (upstream test1542).
Per ADR-0684 (BL-2629) `ConnectionCache.OpeningOwner`, an `AsyncLocal`, is recorded on each connection a `PoolingConnector` opens in that flow (`PoolEntry.Owner`), and `CloseIdleOwnedByAsync(owner)` closes that owner's idle connections, never one in use: the engine's `curl_easy_cleanup`.

Per BL-717 a pooled connection whose `IConnectionSession` multiplexes (HTTP/2) is shared, not
checked out: while its session's `ConcurrentTransferLimit` has streams to spare, a transfer with the
same key gets another `PooledConnection` lease on it (`* Multiplexed connection found`), and once
the limit is taken the next opens its own after `* MAX_CONCURRENT_STREAMS reached, skip (N)`.
`IConnection.IsSharedWithAnotherTransfer` tells the handler whether another lease still holds it,
so only the last one to end reports it left intact; the connection goes back to the pool (or
closes) when the last lease ends, pooled only if every lease marked it reusable and none asked
`ClearTlsAsync`. With `WaitsForMultiplexing` (`-Z` without `--parallel-immediate`, curl's
`CURLOPT_PIPEWAIT`) a transfer that finds a connection with its key still being opened waits
(`MultiplexingNegotiation`) until it holds a session or turns out not to multiplex, as curl 8.18.0
does (measured, BL-717 Notes). A connect that fails takes its connection number before it wakes the
waiting transfer, so the connection that one opens is numbered after it. Once a connection with the key has held a session carrying one
transfer at a time (HTTP/1.x), the key is in `ConnectionCache.KeysKnownNotToMultiplex` and no
transfer to it waits any more, as curl 8.22.0 opens a host's waiting transfers side by side
(ADR-0933, CGR-171). A plain TCP connection straight to the origin is waited for only while
`PlainTcpMayMultiplex` holds, which the engine sets for `--http2` and `--http2-prior-knowledge`
alone: an HTTP/1.x group's transfer finding one busy opens its own (ADR-0937, CGR-172).

Per ADR-0269 (BL-600) `TcpConnector` takes an optional `LocalBinding` (`--interface`, `--local-port`)
and dials every TCP address, a proxy's included, through the internal `LocalBindingTcpDialer`, whose
`LocalBindingAddressChooser` picks the local address for the family dialled (an interface
`INetworkInterfaceLookup` finds, none on Windows; else a host, `localhost` as `::1` first; else the
unspecified address), and calls
`ITcpDialer.DialFromAsync`, whose `TcpDialer.BindLocalEnd` tries each port of the range. A bind that
fails throws `LocalBindException`, a `SocketException`, so `AddressFamilyRace` moves on to the next
address with curl's `from  port 0 failed:` line and returns the last `LocalBindFailure`:
`InterfaceFailed` is exit 45 `Failed binding local connection end`, `BadArgument` (an `ifhost!`
interface part over 254 characters) exit 43, `AddressFamilyMismatch` the usual exit 7.
Per ADR-0295 (BL-1027) the bind writes curl's `-v` lines, texts in `LocalBindLines`, on the target's
`Events`, which `TcpConnector` gives each race's `LocalBindingTcpDialer`: the chooser writes
`Name ... resolved to` and the `Could not resolve host`/`Could not bind to` lines, and `TcpDialer`,
through the `ITcpDialer.DialFromAsync` overload taking `ITransferEvents` (whose default writes nothing)
and `DialFromDeviceAsync`, writes `socket successfully bound to interface` (decided in the covered
`TcpDialer.BindDeviceOrLocalEndAsync`, which the test fake `FakeDeviceBindingTcpDialer` runs too, BL-1076), and `BindLocalEnd` the
`Bind to local port N failed, trying next`, `Local port: N` and `bind failed with errno N` lines.
Per ADR-0292 (BL-1025) QUIC's UDP sockets bind the same way: `TcpConnector` puts the chooser on
`QuicDialRequest.LocalBinding`, and `QuicDialer` binds each socket through
`IUdpChannelOpener.OpenFrom` (`TcpDialer.BindLocalEnd` walks the range) before it reports the trust
anchors; a failed bind moves on to the next address and ends with exit 45, 43 or 7 and the one line
`Failed to connect to <host>:<port> after N ms: <words>`, with no `QUIC connect to` line. Each such line names a `--connect-to` destination
after `via`, as the TCP path does (`QuicDialRequest.FailedToConnect`, BL-7332).
Per BL-1077 an `--interface` name is first bound as a device there too, through
`IUdpChannelOpener.OpenFromDeviceAsync`, whose `UdpChannelOpener` runs the same
`TcpDialer.BindDeviceOrLocalEndAsync` with `TcpDialer.TryBindToDevice` (internal constructor seam for
tests): a plain or `if!` name bound so binds no address or port (the socket then binds any address on
an ephemeral port, as the kernel would on the first send), `ifhost!` goes on to bind its host. Per ADR-0352
(BL-1078) `QuicDialer` passes the target's `Events` to the chooser and to both `IUdpChannelOpener`
methods, so a QUIC bind writes the TCP path's `-v` lines, as curl.se's ngtcp2 build does (measured, BL-1025).

Per ADR-0149 (BL-507) `TcpConnector` takes an optional `UnixSocketAddress` (`--unix-socket`,
`--abstract-unix-socket`, whose name starts with a NUL). With one, every connect dials it through
`ITcpDialer.DialUnixSocketAsync` in place of the host, port and proxy, resolving nothing, then runs
TLS to the URL's host when asked. `-v` shows curl 8.21.0's Windows lines on every platform: `Trying
<name>:0...`, and for a failure `Immediate connect fail for <name>: <reason>` and `connect to <name>
port 0 from  port 0 failed: <reason>` before exit 7 `Failed to connect to <host>:<port> over
unix://<path> after N ms: Could not connect to server`; `<name>` is `UnixSocketAddress.RemoteIpText`,
the path cut to 45 characters (empty for an abstract name). A success is reported opened with the
path as the host and `ConnectionOpenedEvent.UnixSocketRemoteIp`, and returns the whole path (an
abstract name as given) as `ConnectResult.UnixSocketPath`, which `PoolingConnector` keeps in its
`PoolEntry` for the opened and every reused result, so the HTTP handler's left-intact line names
the socket (BL-884). A path too long for `sun_path`
(108 bytes, 104 on macOS, with its NUL) is exit 6 `Unix socket path too long: '<path>'`. The socket
is part of each option group's pool configuration, so different sockets never share a connection.

The DNS-over-HTTPS message codec (ADR-0152, BL-640) is pure code, bytes in and bytes out, as
curl 8.21.0's `lib/doh.c` does it. `DnsQueryEncoder` writes the measured query (ID 0, flags
`0x0100`, one question, QCLASS IN) for a `DnsRecordType`, refusing an empty label or one over 63
bytes and a query over 272 bytes. `DnsAnswerDecoder` returns a `DnsAnswer`: the addresses of the
type asked for (at most 24), the smallest TTL, or a `DnsMessageFailure`; CNAME and DNAME data are
skipped unread as curl 8.22.0 skips them, and an A or AAAA answer with no address decodes (BL-2970).
`DnsMessageFailureText` gives curl's `--trace-config doh` text for each failure. For an SRV query
the decoder also keeps each SRV record as `DnsAnswer.ServiceRecords` (`DnsServiceRecord`). Per
ADR-0312 (BL-707), for an HTTPS (type 65) query it keeps the first four HTTPS records' data
undecoded as `DnsAnswer.HttpsRecordData`, as curl's `doh_store_https` does, and
`ServiceBindingRecordDecoder` decodes one into a `ServiceBindingRecord` (RFC 9460: priority, target,
`alpn`, `no-default-alpn`, `port`, `ipv4hint`, `ech`, `ipv6hint`; other keys skipped), refusing a
malformed one with a `ServiceBindingFailure`.

`DohDnsResolver` (ADR-0152 and its BL-641 amendment) is the `IDnsResolver` behind `--doh-url`. It
takes an `IConnector` for the DoH connections (a `TcpConnector` of its own, built with the system
resolver and the DoH TLS options) and the DoH URL, and for each name POSTs the A query and the AAAA
query, A first (on two connections at once for a first name over plain HTTP; over TLS and for later names as below), each request written byte for byte as curl 8.21.0
writes it (no `User-Agent`; `Host` with the port only when it is not the default). The target
carries `PoolScheme` `https` and names `h2`, `http/1.1` as its `ApplicationProtocols` (ADR-1424), so
the handshake offers both; a connection that picked `h2` carries the same POST on a stream of a
`Curl.Http2` connection, its answer read from the HEADERS and DATA frames (`DohDnsResolver.Http2.cs`,
STD-221), with the `-v` lines `using HTTP/2` and `[HTTP/2] [1]`. Per ADR-1435 (BL-6038), over TLS the
second address query waits for the first one's connection, as curl's `CURLOPT_PIPEWAIT` does: on `h2`
it is stream 3 of that connection (A on 1, AAAA on 3, one connection number, outcomes in the order the
streams end, `left intact` once), and traced, `DohPipeWaitTraceEvents` writes curl 8.18.0's waiting
lines after the first `Trying` (not through a proxy); on HTTP/1.x it runs after the first one's answer.
Per ADR-1441 (BL-6051) the resolver keeps every connection a response leaves open (`DohConnection`,
`DohDnsResolver.ConnectionReuse.cs`) until `DisposeAsync`: a later query takes the kept `h2` one
(a name's two queries on its next two streams) or the lowest-numbered kept HTTP/1.x one, writing
`Reusing existing https: connection with host H`, else opens one; a kept connection that answers
nothing is replaced and the query asked again. One lookup holds a connection at a time, so a lookup
beside another opens its own. `DohResponseReader` reads the
HTTP/1.x response as curl does: `Content-Type` ignored, a `Content-Length`, chunked or close-delimited
(CGR-160, BL-3689) body of at most 3000 bytes, anything else a failure; it hands on the status code, and a status outside 200-299
fails the query undecoded with `[DoH] [DoH] [A] error: HTTP status N`, as curl 8.22.0's
`doh_probe_done` does (BL-2972). It returns the AAAA answer's addresses, then the A
answer's; a query that fails yields none, and none from both makes `TcpConnector` fail with exit 6.
A name `DnsQueryEncoder` refuses is reported, with nothing sent, as `DnsLookupFailure.DohBadLabel` or
`DohNameTooLong` through `IDnsResolverWithFailureReason`, which `NameResolutionFailure` makes curl 8.22.0's
exit 27 `Failed to encode DoH packet [1]` or `[13]` (CGR-158, BL-3687).
Both answers fill one entry, as curl's `struct dohentry`: `DohQueryResult.AsOneEntry` cuts each,
A first, to the 24 addresses the earlier ones left room for (measured, BL-1153). A query that
failed writes curl 8.22.0's `[DoH] [DoH] [A] error ...` line on the trace in place of its completed
line (`DohTraceLines.FailureLine`, BL-2970).
IP literals and `localhost` (`TcpConnector.IsLocalhost`) are answered without a query.
`ResolveHttpsRecordAsync` (ADR-0312, BL-707) POSTs one HTTPS query, for the host on port 443 and
`_<port>._https.<host>` on any other, and returns the answer's first record decoded, its
`EchConfigList` the configuration `--ech` uses, or `null`. Its tests
drive it through `Fakes/FakeConnector`'s `BytesToRead` and through a `TcpConnector` over fakes.
Per ADR-0356 (BL-1102) its `--trace-config doh` lines go to a `FlowScopedTransferEvents`, an
`AsyncLocal` view that `TcpConnector.ResolverEvents` points at the resolving target's events before
each look-up; and `TcpConnector.TracesDnsFilter` wraps a direct connect's events in
`DnsFilterTraceEvents`, which writes curl 8.21.0's `[DNS]` filter lines, the filter's own in curl 8.24.0's wording (`[DNS] [A+AAAA] ...`, BL-7442), with its cache look-up, resolver start and DoH `probe done` lines and, through `DnsAddressRequestTrace`, the `get Nth result` requests (BL-7454; the resolve polls are not written, ADR-2001), around `Trying`,
`Established connection` and `Failed to connect to`. Per ADR-0366 (BL-1157) a direct connect whose
resolver answered nothing writes `Could not resolve host:` (twice, once under DoH) and
`Could not resolve: H:P`, which `DnsFilterTraceEvents` brackets with the negative cache entry and the
exit 6 lines up to `[DNS] [1] shutdown async`; `AsyncResolveTeardownTraceEvents`, wrapped around each
transfer's events by the console, writes `[DNS] [1] destroy async` after `closing connection #N`. Per ADR-0381
(BL-1181) a tunnelling proxy's connect is traced for its first hop, a Unix socket's through
`DnsFilterTraceEvents.StartOverUnixSocket` (`transport=6`), a negative DNS cache entry writes
`Could not resolve host:`, `Could not resolve: H:P` and `Could not resolve: H` (the filter adds its type line
and exit 6), and a looked-up name writes `[DNS] [A+AAAA] resolve complete for H:P`, `[DNS] cached entry for H:P queries=A+AAAA` and, after a refused dial,
`[DNS] [1] shutdown async`. Under `tcp` tracing `ConnectAttemptTraceEvents` holds the lines after `cf_socket_open()` until the dial
ends, so `[TCP] local address` names the end it was bound to (ADR-2049). Per ADR-0357 (BL-1103)
`TcpConnector.TracesSetupFilter` wraps those events in turn in
`SetupFilterTraceEvents`, which writes the setup filter's `happy eyeballing to origin` line before
the first `Trying` and its removal after `Established connection`, so `-vv` prints curl's order. Just before that line the connector writes the HTTP version it picked, for the
schemes that speak HTTP and `rtsp`, `UsesHttp2PriorKnowledge` included, and `SslFilterAddedLine` before every
target's TLS handshake (curl 8.24.0, ADR-0357's BL-7047 amendment).
Per ADR-0357's BL-1160 amendment, with a `HaproxyProtocolHeader` the setup filter also writes
`HaproxyFilterAddedLine` beside the PROXY line, and `TcpConnector.TracesHaproxyFilter` writes the
`[HAPROXY]` filter's removal after the connection is reported opened. Per ADR-0357's BL-1191
amendment `TcpConnector.TracesSocksFilter` hands the SOCKS handshakes the target's events, on which
`SocksProxyTunnel.Trace` writes curl's `[SOCKS]` lines (connecting, the handshake states' pollset
lines, how the destination was resolved, request granted), and under `TracesSetupFilter` a SOCKS hop
writes `[SETUP] added SOCKS filter to H:P` first. Per BL-1186
`TcpConnector.TracesHappyEyeballsTimer` (`--trace-config timer`, `network`, `all`) has
`ConnectAttemptTraceEvents` write `[TIMER] [HAPPY_EYEBALLS] set for <us>ns` and `gives multi timeout in
<ms>ms` as a second family's delay starts, and `cleared` once an attempt connects, before `Connected to`.
Per ADR-0390 and ADR-0401 (BL-1210, BL-1258) it also writes the `[TIMER] [TIMEOUT]` lines of
`TracedTransferTimeout` (`-m`) and the `[TIMER] [CONNECTTIMEOUT]` lines of `GivenConnectTimeout`: both
`set` lines first, then, with the poll round of the wait each ends (curl 8.24.0, BL-7710), every pending timer's `expires in` (under
`TracesTimerExpiry`, nearest first) and the nearest's `gives multi timeout`, from the configured delays.
Per ADR-0357's BL-1195 amendment a plain HTTP connection (`PoolScheme` `http`) dialled under
`TracesTcpFilter` is wrapped in `TcpIoTraceConnection`, which writes `[TCP] send(len=N) -> 0, N` after
each write and `[TCP] recv(len=102400) -> 0, N` after each read, `-> 81, 0` first when the read does
not complete at once, and `TcpConnector` writes no `[TCP] query ALPN` line (curl 8.24.0 writes none, BL-7523). Per its BL-1246 amendment a plain HTTP connection whose topmost filter is SOCKS (a SOCKS `Proxy`, or the pre-proxy of a forward proxy) writes `SocksQueryAlpnLine` after the setup filters' removal, under `TracesSocksFilter` only.
Per its BL-1260 amendment a direct `https` connection dialled under `TracesTcpFilter` is wrapped before the TLS handshake (`TcpConnector.TlsRecordTraceFor`), its records written with `TcpIoTraceConnection.HttpsHandshakeLines` (`recv(len=4096)`) and, once the handshake succeeds, `HttpsApplicationDataLines` (`recv(len=103424)`), and no `query ALPN` line.
Per ADR-0357's BL-1192 amendment `TcpConnector.TracesHttpsConnectFilter` puts
`HttpsConnectFilterTraceEvents` between the `[SETUP]` and `[DNS]` events of a direct connect to an
`https://` origin, writing curl's `[HTTPS-CONNECT]` lines (`added`, `connect, init`, the
`HttpsConnectFirstAttemptVersion` line, poll-round pairs fixed to the loopback counts, `done=1`, the
removal, and `all attempts failed` with the exit code).
The TCP attempt an `--http3` race starts beside a pending QUIC one writes `h3 has not seen any data after 100ms, starting h2` when
`ConnectTarget.QuicConnectProgress`, which `QuicClientConnector` reports to, says the server is silent, else `h3 inconclusive after 200, starting h2` (ADR-1852). The TCP attempt beside QUIC gets `ConnectTarget.RaceStarted`: a direct connect counts its `Failed to connect to` from it and writes no DNS cache lines (BL-7300).
An `--alt-svc` race that starts with TCP writes `h2 has not seen any data after 100ms, starting h3` the same way (BL-7297): the dialled
connection is wrapped in `FirstByteReportingConnection`, which tells `ConnectTarget.TcpConnectProgress` of the first byte read, and
the HTTP handler starts QUIC at half the timeout while that says nothing has come.
A connect whose target has a `ConnectTarget.PhaseProgress` tells it each `ConnectPhase` as it enters it (resolving, dialling, a handshake
over the open TCP connection, a `CONNECT` reply awaited), from which the HTTP handler words a time limit that ends the connect (ADR-2019).
Per ADR-0357's BL-1193 amendment a CONNECT tunnel through an `Http` or `Http10` proxy writes curl's
`[HTTP-PROXY]` and `[H1-PROXY]` lines under `TcpConnector.TracesHttpProxyFilter` and
`TracesH1ProxyFilter` through `HttpProxyTunnelTrace` (carried on the `DialedSocket` as `TunnelTrace`),
with one poll round fixed, the `[HTTP-PROXY]` removal after the setup filter's and `[H1-PROXY] query
ALPN` in place of `[TCP] query ALPN`; under `TracesSetupFilter` that path also writes
`happy eyeballing to proxy H:P` (`SetupFilterTraceEvents.ToProxy`), `HttpProxyTunnelFilterAddedLine` and,
for an origin that speaks TLS, `SslFilterAddedLine` after the tunnel. Per its BL-1255 amendment an `Https`
proxy's tunnel writes the same lines, with `HttpsProxySslFilterAddedLine` before
`HttpProxyTunnelFilterAddedLine` and the proxy's handshake, and the handshake's two poll rounds
(`HttpProxyTunnelTrace.ReportProxyHandshakePolled`) before `CONNECT: ... negotiated`; no `[SSL-PROXY]`
line is written. CONNECT reply heads go to the
`IConnectReplyHeadWritingEvents` the target's events were before any trace filter wrapped them.
The interface is in `Curl.Protocol.Abstractions`, because the protocol handlers' event wrappers implement it too and pass
each head on with its `PassOnAsync` (BL-7458).
Per ADR-0357's BL-1254 amendment the `[HTTPS-CONNECT]` filter goes around a connect through any
proxy and over a Unix socket too (`SetupAndDnsFilterEvents` builds it for every route), with a
poll-round pair after each CONNECT request head and two before `Opened SOCKS connection`; the setup
filter is traced through a SOCKS proxy (`happy eyeballing to origin <proxy>`) and over a Unix socket
(`happy eyeballing to origin <path>:0`), adding an `https://` origin's SSL filter there as well.

Per ADR-0170 (BL-694) `DnsServerResolver` is the hand-built DNS client behind `--dns-servers`,
`--dns-interface`, `--dns-ipv4-addr` and `--dns-ipv6-addr`, measured against curl 8.22.0's c-ares
1.34.8 build. It takes the options verbatim (`DnsServerResolverOptions`) and parses them when it
resolves: `DnsServerList` for the list, `DnsSourceBinding` for the bind addresses; one that does not
parse is `DnsLookupFailure.BadConfiguration`, exit 43. Without `--dns-servers` it asks
`SystemDnsServers`. It sends AAAA and A at once (one family under `-4`/`-6`), each built by
`DnsServerQuery` (the encoder's question plus an ID and an EDNS OPT record with a client cookie
over UDP), to the servers in list order for `Rounds` rounds, waiting `FirstTimeout` doubled each
round on its `TimeProvider`; a truncated reply is asked again over TCP. Replies are matched
(`DnsReplyMatch`) and read through `DnsAnswerDecoder` into a `DnsQueryOutcome`. It implements
`IDnsResolverWithFailureReason`, so `TcpConnector` (the SOCKS4 and SOCKS5 local resolve included, BL-829) and `UdpDatagramConnector` add c-ares' reason
(`DnsLookupFailureText`) in brackets, or make it exit 43, through `NameResolutionFailure`.
`ResolveServiceAsync` looks up SRV records for Kerberos KDC location (BL-689). Its public constructor taking an `IDatagramConnector` sends the UDP queries through `DatagramConnectorDnsSocketOpener` (no TCP retry), for `CURL_DNS_SERVER` behind the harness seam (ADR-0492, BL-2248). Sockets come from
`IDnsSocketOpener`; tests use `Fakes/ScriptedDnsSocketOpener` and `ManualTimeProvider`.

Per ADR-0180 (BL-728) `TcpConnector` takes an optional `QuicDialer`, and its
`ConnectMultiplexedAsync` resolves the host exactly as `ConnectAsync` does (the same DNS cache,
`--resolve`, `--connect-to`, `-4`/`-6` and `-v` lines) and hands the addresses, as a
`QuicDialRequest`, to the dialer. `QuicDialer` races the addresses (`QuicAddressRace`), opening a UDP channel to each
through `IUdpChannelOpener` (`UdpChannelOpener` in production, binding `UdpDatagramChannel` to a
local address and port, or to the first free port of a range through `OpenFrom`), runs `Curl.Quic`'s `QuicClientConnector` with curl's ClientHello and a
`HandBuiltCertificateVerifier`, and returns a `QuicConnection`. Per BL-847 the ClientHello is
curl.se's LibreSSL build's (`QuicClientSettings.CreateLibreSslTlsSettings`) for the Windows build and
the OpenSSL profile's TLS 1.3 parts (`CreateOpenSslTlsSettings`) for the OpenSSL build; `--curves` replaces its groups and key shares,
read by `LibreSslGroupList` in the Windows build (ADR-1923) and by `OpenSslGroupList` in the OpenSSL build; both builds
read `--ciphers`/`--tls13-ciphers` through `OpenSslCipherSuites`, cut to the suites QUIC can protect
(none left is exit 59 with `HandBuiltTlsProvider`'s text), and load `--cert` through
`ClientCertificateLoader.LoadAsOpenSslBuild`, the Windows build keeping a drive letter's colon; failures print curl's `QUIC connect
to` and `Failed to connect to <host>:<port>` lines, and a socket error is exit 56 `QUIC:
recvfrom() ...`, except a refusal (`ECONNREFUSED`, the ICMP port unreachable on Linux and macOS), exit 7 ending with `Failed to connect to <host>:<port> after N ms: Could not connect to server` (BL-6516). An attempt that fails
once the connect's limit has passed ends the connect with exit 28 (ADR-1761). A handshake that
`--connect-timeout` ends writes ngtcp2's handshake expiry, the timeout line and `Failed to connect to`, and the expiry is the error; `-m` writes its
timeout line alone (ADR-1851). A limit spent before the first address is dialled gives its `Trying` line, the timeout line and
`Failed to connect to` (BL-7279). The first address is dialled at once, the next beside it `--happy-eyeballs-timeout-ms` (200 ms)
after the last start, or at once when no attempt is left running; the first handshake to complete wins and the rest are
cancelled. Each attempt has its own 10 s handshake timeout, which `--connect-timeout` replaces and `-m` does not (BL-7354), a connect limit writes its lines once (`QuicRaceReport`), and
`--masque` and CONNECT-UDP tunnels dial one channel (measured with curl 8.24.0, BL-7298). `Failed to connect to` is written
Inside a CONNECT-UDP tunnel a failure is worded by its own message alone, with no `Failed to connect to` line (BL-7394, ADR-1986);
`--connect-timeout` ends the handshake there as `-m` does, exit 28, and `CapsuleDatagramChannel.Break` keeps a failed read, or a failed write to an
HTTP/2 proxy's stream, so that it is worded through `CurlSocketErrorText` (BL-7598, ADR-2039).
once, when the last has failed (BL-7283); it is also the error of ngtcp2's own 10 s handshake timeout, exit 55 (BL-7278). With `--cacert` or `-k` the certificate is judged as the OpenSSL
build judges it on every platform, checking no revocation but `--crlfile`'s; a refused one ends with `Failed to connect to`, after its reason
under `-v` for a wrong name or pin only (ADR-1781). With `--cert-status` the hello asks for the stapled OCSP response and
`StapledCertificateStatus` judges it once the handshake is over, before the pin; anything but good is exit 91 (ADR-1795).
The OpenSSL build refuses, inside the handshake and with exit 60, a response that cannot be decoded and one that was not asked for; the
Windows build passes over the latter (ADR-1868). Any other TLS failure the client finds is exit 60 with no reason, and refused or
missing transport parameters are exit 56, each with verify result 1; an extension the matched TLS library does not know
(`RecognisedTlsExtensions`) is passed over (ADR-1895).
On the Windows build `--capath` without `--cacert` or `--ca-native` is all a QUIC connect trusts
(`ServerCertificateVerification.TrustsCaCertificateDirectoryAlone`), and on every build an unusable `--cacert` (exit 77) or
`--crlfile` (exit 82) fails that address like a refused handshake and the next is tried (ADR-1796). The Windows build has no default hashed
directory over QUIC, where the OpenSSL build trusts `/etc/ssl/certs` beside `--cacert` (ADR-1866). There `--ca-native` with `--cacert` or
`--capath` trusts the roots given beside the Windows stores, which keep their revocation check, and passes over an unusable file
(`ServerCertificateVerification.TrustsOwnRootsBesideTheWindowsStores`, ADR-1867). `--crlfile` without a root given is judged the same way,
so its lists apply to a chain the Windows stores trust (ADR-1897). A root of those stores whose key usage lacks
certificate signing is not trusted over QUIC, because curl does not import it (`EndsAtARootCurlDoesNotImport`, ADR-2022). This project therefore references `Curl.Quic.UnitLibrary`, which lets
`Curl.Networking.UnitTests` see its internals: `Fakes/QuicTestServer` and `QuicTestTlsServer` are
copies of `Curl.Quic.UnitTests`' in-memory server, reached through `Fakes/QuicServerChannelOpener`.
A completed handshake's result carries `MultiplexedConnectResult.PeerCertificates`, what the server sent (ADR-1682).
`PoolingConnector.ConnectMultiplexedAsync` passes straight through to its inner connector.
Per BL-2260 `DatagramConnectorUdpChannelOpener` is the `IUdpChannelOpener` over an `IDatagramConnector`,
which `QuicDialer`'s public `(IUdpChannelOpener, TlsClientOptions, TimeProvider)` constructor takes: each
channel opens to the endpoint's address and port through the connector on its first send or receive,
binds no local end (`--interface`, `--local-port` are the connector's), and a refused open is
`SocketError.ConnectionRefused`. `Curl.Console`'s dialing runner (`InProcessCurl`) uses it, so an
in-process HTTP/3 server answers QUIC; the executable keeps `UdpChannelOpener`.
Per ADR-0250 (BL-942) a target whose `Proxy` is an HTTP, HTTP/1.0 or HTTPS proxy is not
resolved: `TcpConnector.UdpTunnel.cs` dials the proxy, sends curl 8.22.0's CONNECT-UDP request
(`HttpProxyTunnel.BuildConnectUdpRequest`), takes a `101` or `2xx` (`OpensUdpTunnel`), and hands
`QuicDialer.DialThroughTunnelAsync` a `CapsuleDatagramChannel`, which carries each datagram as an
RFC 9297 `DATAGRAM` capsule over the proxy connection. An HTTPS proxy that agrees `h2` under `--proxy-http2` gets an
extended CONNECT instead (`TcpConnector.Http2UdpTunnel.cs`, ADR-2015). The connect's result, or what its cancellation
carries, holds the replies' status, header lines and bytes (`CarryingConnectUdpReplyAsync`, ADR-2037) and that the proxy was
connected, which `%{num_connects}` counts (ADR-2039), and
`TcpConnector.CutShortConnectReply.cs` keeps the lines of a CONNECT or CONNECT-UDP reply a time limit cut short that curl has taken: an ended line is taken once a byte
of the next line has arrived that does not fold onto it (`ConnectReplyHeadOutput.IsFollowedByANewLine`, BL-7606). A CONNECT
reply that is closed, fails or grows too large in the middle of a continuation loses the line it continues too
(`HttpProxyTunnel.GivenUpReply`, BL-7632). A socket error wherever in the head is `Recv failure: ...` and keeps only the
lines taken; a TLS end without `close_notify` after a byte, or a reset on a CONNECT resent on a connection the proxy had
closed, is `Proxy CONNECT aborted` (BL-7636). The 307200-byte total (`Too large response headers`) counts the lines taken,
unfolded (`ConnectReplyHeadSize`), so the line that crosses it is written and counted; one with a NUL, a stray CR or no
colon is refused for that first (BL-7637). Per ADR-0357's BL-1320 amendment it writes
curl's `Establishing HTTP proxy UDP tunnel to`, request head and reply lines, and goes through the
`[SETUP]` (to proxy) and `[HTTPS-CONNECT]` filters as a direct QUIC connect does, the CONNECT
tunnel `--http3` tries next going on from its state. Tests run the handshake through
`Fakes/CapsuleQuicProxyConnection`, which feeds the capsules to a `QuicTestServer`.
`TcpConnector.OpenUdpTunnelAsync` (`IConnector`'s, ADR-1546's BL-6468 amendment) opens the same tunnel
for an extension's UDP protocol (coap, coaps, dns, webtransport) and hands back the `CapsuleDatagramChannel`
itself, numbered as a connection; `PoolingConnector` forwards it unpooled. With a
`preProxy` the HTTP or HTTPS proxy of that tunnel is reached in a SOCKS tunnel, as a CONNECT's is (`DialProxyThroughFirstHopAsync`),
while `ConnectMultiplexedAsync` refuses it, exit 3 `HTTP/3 is not supported over a SOCKS proxy`, as curl 8.24.0 does (BL-7107, ADR-1720). Tests echo the tunnel through
`Fakes/EchoingUdpTunnelProxyConnection`. Through a SOCKS5 or SOCKS5h proxy the same method opens a UDP ASSOCIATE
association instead (`TcpConnector.Socks5UdpAssociation.cs`, BL-6469, RFC 1928 section 7): `Socks5Handshake.AssociateUdpAsync`
runs the greeting, authentication and request on the control connection, and `Socks5UdpRelayChannel` sends each datagram to
the relay behind the section 7 header and keeps the control connection open until it is disposed. Tests put
`Fakes/ScriptedRelayDatagramChannel` in place of the relay's socket through `TcpConnector.OpenSocks5RelayChannel`.

Per ADR-0222 (BL-920) `TcpConnector` and `PoolingConnector` write the connect steps to
`ConnectTarget.DiagnosticLog` (`--log-level`) through `NetworkDiagnosticLog`, the one place that
formats them and tests `IsEnabled` first: `dns` the addresses a name resolved to (cache or lookup,
elapsed ms) at `info` and a name with none at `warning`; `connect` each address dialled at
`verbose`, each failed dial at `warning`, the connection made at `info`, the pool's reuse decision
at `verbose`, and every failed connect (with its `CurlExitCode`) or escaping exception (type and
message) at `error`; `proxy` the CONNECT or SOCKS handshake at `verbose` and the tunnel at `info`;
`tls` the handshake's version, cipher suite, ALPN and route (`IHandshakeReportingTlsProvider.Route`)
at `info`, each certificate and the chain verdict at `verbose`, a failed handshake at `error`;
`quic` the dial at `verbose`, the connection at `info`, a failure at `error`. The handshake's details
come from the `TlsHandshakeEvent` the provider reports, caught by `HandshakeCapturingTransferEvents`,
which wraps the target's events only when `warning` is on. Per BL-968 the `tls` info line ends with
why the options chose the hand-built client (`IHandshakeReportingTlsProvider.RouteReason`, the first
row of `TlsClientRouting.Reason`'s table that holds); a certificate `--ssl-revoke-best-effort`
accepted with its revocation status offline or unknown (`PeerVerification.RevocationCheckIncomplete`,
passed by `SslStreamTlsProvider` to the capturing events) is a `tls` `warning`; a Unix domain socket
connection is a `connect` `info` line, a refused one the usual `connect` `error`; and
`UdpDatagramConnector`, given the run's `IDiagnosticLog`, logs its resolve as `dns` `info` (a
`--resolve` entry, and a host the `DnsCache` of `WithDnsCache` holds (BL-7547), as from the DNS cache), a name with none as `dns` `error`, the channel as
`connect` `info` and no channel as `connect` `error`. A proxy is named by kind, host and port and
no credential, pass phrase or `Proxy-Authorization` reaches the log; `Curl.Tls` and `Curl.Quic`
log nothing themselves. Tests record lines through `Fakes/RecordingDiagnosticLog`.

Everything else takes the Abstractions contracts (`IDnsResolver`, `ITlsProvider`,
`IConnection`, `IDatagramChannel`) or `ITcpDialer`, plus an injected `TimeProvider`, so the tests in
`Curl.Networking.UnitTests` drive every branch with fakes and no network.
`StreamConnection` wraps any `Stream`, so it is tested over a `MemoryStream`. Per ADR-0419
(BL-1450) on Windows it reports a read failing with `SocketError.ConnectionAborted` as
`ConnectionReset` (`ReportsAbortedReadAsReset`), since Windows gives a receive issued a few
milliseconds after a peer's RST WSAECONNABORTED where curl's prompt `recv` sees WSAECONNRESET; per
ADR-0708 (BL-2821) not when the last write found unread bytes on the socket (`HasUnreadBytesOrEndBeforeWrite`),
as test1802's proxy leaves after its CONNECT reply before closing, where curl prints the abort,
nor per ADR-0878 (BL-3304) when it found the peer's unread FIN, as on a kept connection the server
closed and curl reused. The peek for that FIN never waits, as the read a connection keeps pending can
empty the socket first (ADR-1807, BL-7156). A read its own token cancelled that fails with
`SocketError.OperationAborted`, as Windows ends a `NetworkStream` read a cancel meets as it starts,
ends as an `OperationCanceledException`, so `-m` and the other time limits report themselves and not
exit 56 (BL-7690). A write ends the same way, so they are not reported as exit 55 (BL-7691). Off Windows a write checks nothing first (ADR-1386, BL-5939): on Linux
the peek would take a reset socket's pending error. On Linux `WriteAsync` sends without blocking, at once while the socket is writable
and otherwise once a second, as libcurl's speed-check wake does (`SendsAsSpaceFrees`, `WaitForRoomToSend`,
ADR-1946, BL-7219). `UdpDatagramConnector` opens channels
through an internal seam, so its tests need no socket. `UdpDatagramChannelTests` opens,
cancels and disposes local UDP sockets without sending anything.
`SslStreamTlsProviderTests` runs real handshakes against a server-side `SslStream` over
the in-memory `Fakes/InMemoryDuplexStream` pair, with a self-signed certificate made in
the test, so TLS is tested without a socket. `TcpConnectionListenerTests` and
`TcpPendingConnectionTests` bind local TCP sockets without connecting to them
(`TcpPendingConnection.HasConnectionWaiting`, which polls the listening socket, is pinned on one nothing connects to, BL-2638),
except `TcpPendingConnectionTests`' one accept of a loopback peer that sends nothing, which sees the
FIN when the accepted connection is disposed, so the accepted socket stays owned (AF-0458, ADR-1022). The tests that
connect or send bytes are the loopback tests in `TcpDialerTests` (TCP and Unix socket), `UdpDatagramChannelTests`,
`TcpConnectorTests.LocalEndPoint` (plain and over TLS) and the accepting test in `TcpConnectionListenerTests`, tagged
`[TestCategory("Integration")]`, as is `DnsSocketOpenerTests`' TCP connect. Per ADR-0083 the members only those tests can reach,
`TcpDialer.DialAsync`, `TcpDialer.DialFromAsync` with the `DialBoundAsync` both run, `TcpDialer.DialUnixSocketAsync`, `TcpPendingConnection.AcceptStreamConnectionAsync` (behind the internal
`AcceptConnectionAsync` seam), `UdpDatagramChannel.SendAsync`, `UdpDatagramChannel.ReceiveAsync` and `DnsSocketOpener.ConnectStreamAsync`,
carry `[ExcludeFromCodeCoverage]`, so the fast-run coverage gate holds without the network.
Keep them thin: logic added there is not measured.
