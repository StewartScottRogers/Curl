# Curl.Tls.UnitLibrary: internals

How this project works, by type and feature. Its rules are in `CLAUDE.md` beside this file.

A hand-built TLS client for what `SslStream` cannot do, and for QUIC. ADR-0140
(`Documentation/Planning/Decisions/ADR-0140-the-hand-built-tls-client-runs-quic-always-and-tcp-only-where-sslstream-cannot.md`)
decides what it does and when Curl uses it: always inside QUIC, where RFC 9001 hands
handshake bytes to CRYPTO frames and takes secrets per encryption level, and over TCP
only for what `SslStream` cannot offer (`--curves`, `--sigalgs`, `--tls-earlydata`,
`--ssl-sessions`, `--no-sessionid`, `--ech`, `--cert-status`, TLS 1.0 and 1.1
where the operating system disables them, `--ssl-allow-beast`). Everything else stays on
`SslStreamTlsProvider` in `Curl.Networking.UnitLibrary`.

Namespace `Curl.Tls`. What is here so far: the handshake message codecs (BL-698), the
TLS 1.3 key schedule (BL-697), the TLS 1.3 client handshake (BL-699, ADR-0146), the
TLS 1.2, 1.1 and 1.0 PRF and record protection (BL-702, ADR-0150), the TLS 1.2,
1.1 and 1.0 client handshake (BL-703, ADR-0154), TLS 1.3 over a byte stream
(BL-700, ADR-0157), TLS 1.2, 1.1 and 1.0 over a byte stream (BL-815, ADR-0249), and
the stapled OCSP response check for `--cert-status` (BL-705, ADR-0173), TLS 1.3
certificate decompression (BL-786, ADR-0199), TLS 1.3 and TLS 1.2 offered in one
ClientHello (BL-821, ADR-0205), post-handshake client authentication (BL-880),
and Encrypted Client Hello (BL-706, ADR-0233).

- `HandshakeMessageReader` frames handshake bytes into `HandshakeMessage`s (type and
  body); an unknown type is `unexpected_message`. The handshakes and streams also give it a judge of the
  header, so a type that may not come now, or a body longer than `HandshakeMessageLimits` allows its type, is
  refused before the body arrives (`MessageRefusedByHeader`). `CertificateDer` finds bytes after a certificate's
  DER (`CertificateLengthMismatched`). Both as OpenSSL does (BL-7327, ADR-1898). For a message wrong inside,
  `TlsReadFault` says what OpenSSL names, beside the alert (`ReadFault`; BL-7346, ADR-1967), and so it does for a
  record that does not decrypt, by cipher suite (BL-7360, ADR-1982). `OpenSslHandshakeRecordRules`, applied when
  the settings' `AppliesOpenSslRecordRules` is on, passes over up to 4 warnings and 32 empty records in a row during a
  handshake, as OpenSSL does, and refuses the next (BL-7040, ADR-1997); without it the first alert ends the handshake.
- One record per message with `Encode()` (header included) and `Decode(body)`:
  `ClientHello`, `ServerHello` (`IsHelloRetryRequest`), `EncryptedExtensions`,
  `CertificateRequest`, `CertificateMessage`, `CertificateVerify`, `Finished`,
  `NewSessionTicket`.
- One static codec per extension (`KeyShareExtension`, `SupportedVersionsExtension`,
  `PreSharedKeyExtension` and the rest), with a method pair per message shape.
- Decoders return `TlsDecodeResult<T>`: the value or a `TlsAlertDescription`, never an
  exception. They read through the internal `TlsReader`, whose first failure sticks, so
  a decoder reads in a straight line and checks once in `Finish`; a repeated extension
  in one block is `illegal_parameter`, any length past its end is `decode_error`.
- `HkdfLabel` (public, for QUIC): `Encode` builds RFC 8446's `HkdfLabel` info block with
  the `tls13 ` prefix, `Expand` is HKDF-Expand-Label over the BCL's `HKDF`.
- `Tls13KeySchedule` (`Sha256`, `Sha384`): pure functions for RFC 8446 section 7 - the
  early, handshake and master secrets, every Derive-Secret by its RFC name, traffic keys
  and IVs (`Tls13TrafficKeys`), Finished keys and verify data, PSK binders, the
  resumption PSK, and the KeyUpdate secret. Secrets are passed in and returned; the
  handshake holds them.
- `TranscriptHash` accumulates handshake messages (header included) and reads the hash
  without ending it; `ReplaceWithMessageHash` swaps the first ClientHello for the
  `message_hash` message after a HelloRetryRequest; `Clone` copies it for a post-handshake
  exchange that must not change it.
- `Tls13ClientHandshake`: the I/O-free TLS 1.3 client state machine. `Start()` returns
  the ClientHello; `Receive(level, bytes)` takes server handshake bytes at an encryption
  level (`TlsEncryptionLevel`) and returns a `Tls13HandshakeOutput`: bytes to send per
  level, `Tls13TrafficSecret`s installed per level and direction, completion, or a
  `TlsHandshakeFailure` (the alert to send, and a rejected chain's reason). Covers
  HelloRetryRequest (cookie included), the TLS 1.3 suites (`Tls13CipherSuite`), ALPN,
  SNI, CertificateVerify with RSA-PSS (RSAE and PSS keys), ECDSA P-256/384/521 and
  brainpoolP256r1/384r1/512r1 (RFC 8734), Ed25519, Ed448 and ML-DSA-44/65/87, the server Finished, an optional client certificate
  (`TlsClientCertificate`), and NewSessionTicket after completion. With `post_handshake_auth`
  in `Tls13ClientSettings.ExtensionOrder` the hello offers it, and a CertificateRequest
  after completion (its context non-empty, else `illegal_parameter`) is answered at the
  Application level with Certificate (echoing the context), CertificateVerify when a
  certificate fits, and Finished keyed from the client application traffic secret in force,
  over a clone of the handshake transcript plus the request (RFC 8446 section 4.6.2); not
  offered, it is `unexpected_message`.
- Certificate compression (RFC 8879, ADR-0199): `CompressedCertificate` is the message
  codec, and `Decompress(offered)` returns the Certificate body through `ZLibStream`,
  `BrotliDecoder` or `Curl.Zstandard`'s `ZstandardDecoder` when the algorithm was offered
  and the data decompresses to exactly `uncompressed_length`. With
  `Tls13ClientSettings.CertificateCompressionAlgorithms` (codes in
  `CertificateCompressionAlgorithm`) the ClientHello offers `compress_certificate` and the
  handshake takes a CompressedCertificate in place of the Certificate; anything that does
  not decompress is `bad_certificate`.
- `ClientHelloProfile` (BL-787): ADR-0140's three measured hellos as data -
  `Schannel`, `OpenSsl` (OpenSSL 3.5.5) and `LibreSsl` (curl.se's LibreSSL 4.2.1 build, with the signature algorithms, groups and key shares of curl 8.24.0's HTTP/3 hello, BL-7260, BL-7322):
  record version, suites, extension order and each extension's list. `Build(host, random,
  sessionId, keyShares)` returns the build's ClientHello byte for byte; `EncodeRecord`
  wraps it in the record header. Options change the lists with `with`, never the order.
  The typed codecs those hellos needed: `EcPointFormatsExtension`,
  `SessionTicketExtension`, `ExtendedMasterSecretExtension`, `EncryptThenMacExtension`,
  `PostHandshakeAuthExtension`, `CompressCertificateExtension`; also
  `CertificateAuthoritiesExtension` from ADR-0140's supported list.
- `Tls13ClientSettings`: suites, groups, key share groups, signature algorithms, ALPN,
  legacy session ID on or off, the ClientHello extension order and verbatim extra
  extensions (`padding` in the order pads a 256-to-511-byte hello to 512).
- Key shares: `X25519KeyShare`, `X448KeyShare`, `EcdhKeyShare` (NIST curves, and secp224k1, secp224r1 and secp256k1 as LibreSSL shares them, points
  checked by `SecPrimeCurve`), `BrainpoolKeyShare` (TLS 1.2's brainpool curves over
  `Curl.Cryptography`'s `BrainpoolEcdh`, BL-803, and their RFC 8734 `tls13` groups,
  BL-1049), `FfdheKeyShare` (RFC 7919 groups),
  `X25519MlKem768KeyShare` (BL-879: the ML-KEM-768 encapsulation key then the X25519
  key out, the 1088-byte ciphertext then the server's X25519 key in, the ML-KEM secret
  then the X25519 secret as the shared secret), `MlKemKeyShare` (MLKEM512/768/1024: the
  encapsulation key out, the ciphertext in) and `EcdhMlKemKeyShare` (SecP256r1MLKEM768 and
  SecP384r1MLKEM1024, curve first: the point then the encapsulation key out, the server's
  point then the ciphertext in, the ECDH secret then the ML-KEM secret; BL-1049);
  `TlsNamedGroup` names them. A server share of the wrong length is `illegal_parameter`.
  The server's encapsulations live in the tests (`X25519MlKem768ServerShare`,
  `MlKemServerShare`), since the client never needs them; `KeyShareKnownAnswers` holds
  OpenSSL 3.5.5's known answers for the new shares.
- TLS 1.3 over a byte stream (ADR-0157): `Tls13RecordProtection` is one direction under
  one traffic secret (RFC 8446 section 5.2 nonces, no padding sent, peer padding removed,
  every TLS 1.3 suite: GCM, ChaCha20-Poly1305, CCM, and CCM8 with its 8-byte tag,
  BL-811). The internal
  `Tls13RecordLayer` reads whole records off the caller's `Stream` and holds a protection
  per level. Both record layers read through `TlsRecordReader`, which keeps the part of a record that has arrived when a read is
  cancelled, so the next read goes on from there (BL-7336). What a read of either client stream does with a whole record - answer a
  CertificateRequest, renegotiate, send the alert of a refusal - is a `RecordAnswer` that a cancelled read leaves running for the
  next read to finish (BL-7353). `Tls13ClientConnection.ConnectAsync` runs `Tls13ClientHandshake` over it
  (middlebox compatibility `change_cipher_spec` included) and returns a
  `Tls13ConnectResult`: a `Tls13ClientStream` or a `TlsHandshakeFailure` whose `Origin`
  (`TlsHandshakeFailureOrigin`) says who ended it. `Tls13ClientStream` reads and writes
  application data like `SslStream`'s stream, handles NewSessionTicket (the newest
  `MaximumTicketsKept` are held), KeyUpdate (one the server asks for goes out before the next
  application data, as OpenSSL's does, so a read never waits for a held-up write, BL-7302) and a
  post-handshake CertificateRequest (answered, with its context echoed, under the record layer's write lock, so a
  KeyUpdate cannot slip between keying the Finished and sending it),
  returns 0 at `close_notify` or a bare transport end (`CloseNotifyReceived` tells them
  apart), and throws `TlsAlertException` for any other alert. The AEADs behind
  `ITlsAead` (`AesGcmTlsAead`, `AriaGcmTlsAead`, `ChaCha20Poly1305TlsAead`) serve both
  TLS 1.2 and 1.3; `AesCcmTlsAead` (over `Curl.Cryptography`'s `AeadAesCcm`) serves both too.
- `TlsPrf` (`Md5Sha1` for TLS 1.0 and 1.1, `Sha256`, `Sha384`): the PRF of RFC 2246 and
  RFC 5246, the master secret, the extended master secret (RFC 7627), the key block and
  both Finished `verify_data`s. `Tls12KeyBlock.Partition` divides the key block into each
  side's `Tls12WriteKeys` by the lengths `Tls12RecordProtectionParameters` (version,
  `Tls12BulkCipher`, `Tls12MacAlgorithm`, encrypt-then-MAC) implies. ADR-0140 names this
  pair `Tls12RecordLayer`; it is built as the two connection states below.
- `Tls12RecordWriteState` fragments content to 2^14, protects each record and writes
  its header; `Tls12RecordReadState.Unprotect` takes one record's fragment and returns
  the content or `bad_record_mac` / `record_overflow`. Each holds its own sequence number;
  `CreatePlaintext` is the initial state. Record layouts: null with or without a MAC, CBC
  (AES, Camellia, 3DES) MAC-then-encrypt or encrypt-then-MAC (RFC 7366), with TLS 1.0's
  chained IVs or explicit random IVs from `ITlsRandomSource`, and TLS 1.2 AEAD (AES-GCM,
  ARIA-GCM and AES-CCM/CCM8 with the sequence number as the explicit nonce,
  ChaCha20-Poly1305 with the XORed nonce), and RC4 stream records
  (`Tls12StreamRecordCipher`, the keystream running on across records). TLS 1.0 CBC
  writes an empty record before application data unless `insertEmptyFragment` is off (`--ssl-allow-beast`). CBC padding is checked with masks
  (`Tls12CbcPadding`) and the MAC with `Tls12RecordMac.VerifyInFixedBlocks`, which hashes
  the same number of blocks whatever the padding (`FixedBlockHmac`, BL-795).
- `Tls12ClientHandshake`: the I/O-free TLS 1.2, 1.1 and 1.0 client state machine.
  `Start()` returns the ClientHello; `ReceiveHandshake(bytes)` takes handshake record
  content and `ReceiveChangeCipherSpec(content)` the server's ChangeCipherSpec; each
  returns a `Tls12HandshakeOutput` of `Tls12OutgoingMessage`s (handshake messages and
  the client's ChangeCipherSpec, in order), completion, or a `TlsHandshakeFailure`. It
  exposes `RecordProtection` and `KeyBlock`: the caller switches its write state after
  sending the ChangeCipherSpec and its read state after the server's is accepted. Key
  exchanges: ECDHE (X25519, P-256/384/521, and x448 and brainpoolP256r1/384r1/512r1 when
  offered, ADR-0219), DHE with the server's group (1024 bits at
  least, authenticated by RSA or DSA), RSA and anonymous; the ECDHE and DHE suites RSA authenticates
  also take an `id-RSASSA-PSS` server certificate, which the RSA key exchange refuses (ADR-1865); `Tls12CipherSuite` holds the 104
  suites the record layer can protect (`Tls12KeyExchange`, `Tls12Authentication`, bulk
  cipher, MAC, PRF). Covers the ServerKeyExchange signature (TLS 1.2 schemes, and TLS
  1.0/1.1's MD5+SHA-1 RSA and SHA-1 ECDSA and DSA; DSA is checked with
  `Curl.Cryptography`'s `DsaSignature`, ADR-0211), `renegotiation_info` (a server without it is refused), extended
  master secret, encrypt-then-MAC, ALPN, SNI, `status_request` with the CertificateStatus
  handed to the verifier with the chain, resumption by session ID and by ticket
  (`Tls12Session`, `Tls12NewSessionTicket`; an empty ticket is ignored, so the session ID still resumes), and an optional client certificate (an RSA
  key cannot yet sign TLS 1.0/1.1's CertificateVerify, so it sends an empty Certificate).
  A HelloRequest during a handshake is ignored; `CreateRenegotiation()` gives the handshake
  that renegotiates a completed one (`Tls12RenegotiatedHandshake`, ADR-1760). The TLS 1.2 codecs: `Tls12CertificateMessage`,
  `Tls12CertificateRequest`, `Tls12ServerKeyExchange` (`Tls12EcdheParameters`,
  `Tls12DheParameters`), `Tls12ClientKeyExchange`, `Tls12CertificateVerify`.
- `Tls12ClientSettings`: version range, suites (and the renegotiation SCSV), ECDHE
  groups, TLS 1.2 signature algorithms, ALPN, `status_request`, whether to offer
  `session_ticket`, `extended_master_secret` and `encrypt_then_mac`, the session to
  resume, the client certificate, TLS 1.0 CBC's empty fragment
  (`InsertEmptyFragment`, off for `--ssl-allow-beast`), and `PadHello`
  (a 256-to-511-byte hello padded to 512, `padding` last, ADR-0365), and `KeyLog`, an
  `ITlsKeyLog` handed the `CLIENT_RANDOM` entry (client random, master secret) once the keys
  are installed, for `SSLKEYLOGFILE` (ADR-0518, BL-2327); `Tls13ClientSettings.KeyLog` likewise gets
  `CLIENT_EARLY_TRAFFIC_SECRET` (early data offered), the two handshake traffic secrets after the
  ServerHello, and `CLIENT_TRAFFIC_SECRET_0`, `SERVER_TRAFFIC_SECRET_0` and `EXPORTER_SECRET` after the
  server Finished, OpenSSL's order, with the transcript hello's random (BL-2339). The
  ClientHello's extensions follow OpenSSL's order.
- TLS 1.2 and below over a byte stream (ADR-0249): the internal `Tls12RecordLayer` reads
  whole records off the caller's `Stream`, removes their protection with the read state in
  force and writes under the write state in force; the ClientHello record carries TLS 1.0,
  later records the negotiated version, and a record read with another is
  `protocol_version`. `Tls12ClientConnection.ConnectAsync` runs `Tls12ClientHandshake`
  over it, switching each state at its ChangeCipherSpec, and returns a
  `Tls12ConnectResult`: a `Tls12ClientStream` or a `TlsHandshakeFailure` with its
  `Origin`. `Tls12ClientStream` behaves as `Tls13ClientStream` does (0 at `close_notify`
  or a bare transport end, `CloseNotifyReceived`, `TlsAlertException`, `ShutdownAsync`)
  and renegotiates at a HelloRequest through `Tls12ClientConnection.RenegotiateAsync` before the
  read returns, keeping application data sent before the ServerHello and holding writes (ADR-1760).
  While a write is held up by a server that has stopped reading, it reads on instead and renegotiates once that write ends,
  so an alert, a bad record or a response still arrives. In both streams a read that ends in a fatal alert leaves the alert unsent
  while a write is held up, so that the read never waits for it (BL-7325).
- One ClientHello for both (ADR-0205): `TlsClientConnection.ConnectAsync` takes a
  `TlsClientSettings` (a `Tls13ClientSettings` and a `Tls12ClientSettings` with a TLS 1.2
  ceiling and perhaps a session to resume, whose ticket or session ID the hello then carries) and sends the TLS 1.3 hello with the TLS 1.2 half added
  through the internal `Tls13ClientSettings.LowerVersions` (versions in
  `supported_versions`, suites, signature schemes, and the TLS 1.2 extensions the TLS 1.3
  order does not build). It reads the server's first handshake message through the internal
  `ServerHelloReplayStream`, which then replays what it read: a ServerHello without
  `supported_versions` continues in `Tls12ClientHandshake.StartFrom(sent)` (either
  downgrade sentinel is `illegal_parameter`), anything else in the TLS 1.3 client. It returns
  a `TlsConnectResult` with a `Tls13ClientStream` or a `Tls12ClientStream`, or the failure.
- Encrypted Client Hello (RFC 9849, ADR-0233): `EchConfigList.Decode` reads an
  `ECHConfigList` (malformed is `decode_error`, other versions skipped) into `EchConfig`s
  with their `EchCipherSuite`s; `SupportedConfig` is the first one HPKE can seal to.
  With `Tls13ClientSettings.EncryptedClientHelloConfigs` holding one (and
  `encrypted_client_hello` in the order), the internal `EchClientHello` builds the inner
  hello (real SNI, TLS 1.3 alone, section 6.1.3 padding) and seals it with
  `Curl.Cryptography`'s `Hpke` into the outer hello (the public name, the same key shares);
  the handshake checks the confirmation in the HelloRetryRequest and ServerHello, runs on
  the inner hello when accepted (`EncryptedClientHelloAccepted`), and on a rejection
  verifies the chain for the public name, keeps `EncryptedClientHelloRetryConfigs` and
  fails with `EchRequired` after the server's Finished. `SendEncryptedClientHelloGrease`
  sends GREASE when no config is supported. An ECH offer resumes (BL-960): the ticket and
  its binder (over the inner transcript) go in the inner hello, a GREASE `pre_shared_key`
  of the same lengths in the outer one, `early_data` in both or neither, and early data
  under the inner hello's early secret; a `pre_shared_key` in a ServerHello that rejected
  ECH is `illegal_parameter`. `EncryptedClientHelloExtension` is the extension codec.
- `ITlsRandomSource` supplies the random, session ID, key shares, DHE exponent, RSA
  pre-master secret and ECH's inner random, HPKE ephemeral key and GREASE bytes;
  `SystemTlsRandomSource` is the production one.
- `IServerCertificateVerifier` gets the chain as a `ServerCertificateChain` (DER
  certificates, SNI name, stapled OCSP response) and answers a `ServerCertificateVerdict`.
- `CertificateIssuance.IsIssuedBy(certificate, issuer)` tells whether one certificate issued another, by name and
  signature; `--dane` finds the server's certification path with it (ADR-1803).
- OCSP stapling (ADR-0173): `OcspStapleVerifier.Verify(response, chain, now)` checks a
  stapled response (RFC 6960) in curl's OpenSSL order and returns an
  `OcspStapleOutcome` (`OcspStapleStatus` and the CRL reason or `responseStatus`); an
  expired response, or one whose `thisUpdate` is more than four days old (ADR-1823), is `Expired` whatever its status
  (ADR-1795). A
  delegated responder outside its validity at `now` is `ResponderNotAuthorised` (no
  leeway); `VerifyForSchannelRevocationCheck`, the Windows stapled-status and
  below-anchor checks' entry, accepts one not yet valid, as curl's Schannel build does
  (ADR-1438), and refuses one with a CRL distribution point or an AIA OCSP address and no
  `id-pkix-ocsp-nocheck` (ADR-1488). Only a SHA-1 `CertID`
  names the certificate (ADR-1431). Bytes after the response are not read (ADR-1894). A response in
  BER is read too: its signed data gets DER lengths from `BerLengthNormalisation`, and the signature is
  checked over that form, or for Schannel over the bytes as sent (ADR-1913). It
  reads with the internal `OcspBasicResponse`, `OcspSingleResponse` and
  `OcspCertificateFields`, and maps signature and `CertID` hash OIDs with
  `OcspSignatureAlgorithm`, which verifies an RSASSA-PSS signature with the MGF1 hash and
  salt length its parameters state, through `Curl.Cryptography`'s `RsaPssVerification`
  (ADR-1432). With `RequestOcspStatus` (and the settings' `TimeProvider`)
  both handshakes run it once the verifier accepts the chain, expose `CertificateStatus`,
  and fail anything but good with `bad_certificate_status_response` and
  `TlsHandshakeFailure.CertificateStatusRejection`. Three TLS 1.3 settings follow the matched library where the server sends what
  was not asked for: `IgnoresUnrequestedOcspResponse`, `RefusesUndecodableOcspResponse` (its bytes are
  `TlsHandshakeFailure.UndecodableOcspResponse`) and `RecognisedExtensions`, outside which an extension not offered is passed over
  (ADR-1868, ADR-1895).
- Signatures: `TlsSignatureScheme` (codes, the TLS 1.3 and TLS 1.2 scheme tables - the
  brainpool `tls13` schemes and `mldsa44/65/87` are TLS 1.3 only; TLS 1.2 adds
  `rsa_pkcs1_*` (SHA-224 included), `ecdsa_sha1`, `ecdsa_sha224` and the five `dsa_*`
  (verify only) and binds `ecdsa_*` to no curve; `ed448` is in both, so every scheme of
  `ClientHelloProfile.OpenSsl` is checkable (BL-940) - TLS 1.0/1.1's
  legacy signatures, and the CertificateVerify content), `TlsCertificatePublicKey` (a
  certificate's `SubjectPublicKeyInfo`, the signature checks - a brainpool ECDSA key with
  `Curl.Cryptography`'s `BrainpoolEcdsa`, ADR-0219, Ed448 and ML-DSA with its `Ed448`
  and `MlDsa`, SHA-224 hashed with its `DsaSignature.HashData`, and `rsa_pkcs1_sha224`'s
  DigestInfo block checked with the public operation as TLS 1.0's MD5+SHA-1 block is -
  and the RSA pre-master secret encryption), `TlsSigningKey` with `RsaTlsSigningKey`, `EcdsaTlsSigningKey`,
  `Ed25519TlsSigningKey`, `Ed448TlsSigningKey` and `MlDsaTlsSigningKey` (`CanSign` and `Sign` take TLS 1.3's schemes, `CanSignTls12` and `SignTls12` TLS 1.2's, for a handshake run elsewhere, ADR-2054; `RelayedTlsSigningKey`, which signs through an owner outside the library, ADR-2057; and `SpoiledSignatureTlsSigningKey`, which flips a byte of another key's signatures, BL-7378; `Ed448` and `MlDsa`'s over
  `Curl.Cryptography`'s `Ed448` and `MlDsa`, empty context, BL-1064). `RsaTlsSigningKey`'s `RsaPssKeyRestriction` holds an
  `id-RSASSA-PSS` key to the one hash its parameters name (ADR-1865); when they name another one for MGF1, it signs with
  `Curl.Cryptography`'s `RsaPssSigning` (ADR-1890). A key whose parameters ask for a longer salt than that hash is
  still chosen, but `RequiresLongerSaltThan` ends the handshake with `internal_error` after the Certificate, and in TLS 1.2 the
  ClientKeyExchange, went out (`TlsHandshakeFailure.ClientKeyRequiresLongerSalt`, ADR-1889).
- Tests: `Tls13TestServer` and `Tls12TestServer` in `Curl.Tls.UnitTests` are in-memory
  servers built from these codecs; `Tls12TestServer` resumes from a shared
  `Tls12TestSessionCache` and signs TLS 1.0/1.1 RSA with `BigInteger` (test code only).
  `Tls13TestServer.ConfirmEch` makes it an ECH backend, and `EchTestFrontEnd` (with
  `EchTestConfig`) is the client-facing server that opens the outer hello for it.
  `Tls13RecordTestServer` and `Tls12RecordTestServer` put them on the server end of an
  `InMemoryPipe`.
