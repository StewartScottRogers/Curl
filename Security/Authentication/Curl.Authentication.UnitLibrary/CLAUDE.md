# Curl.Authentication.UnitLibrary

Phase 2.

Basic, Digest, NTLM, Negotiate/SPNEGO/Kerberos, Bearer, AWS SigV4, and the SASL
mechanisms the mail handlers use (`SaslAuthenticator`: PLAIN, LOGIN, EXTERNAL, XOAUTH2,
OAUTHBEARER, CRAM-MD5 and DIGEST-MD5, the last as SSPI on Windows, and GSSAPI
through a security context, NTLM gone as curl 8.24.0 dropped it, BL-6743; ADR-0121, ADR-0123, ADR-0139, ADR-0184), and the netrc reader (`NetrcFile`: which login and
password curl 8.21.0 picks from `--netrc-file` text, BL-503).

Negotiate (BL-527, ADR-0142, ADR-0176): `RankedHttpAuthenticator.CreateAuthorizationAsync`
hands a Negotiate pick to `NegotiateHttpAuthenticator`, which asks an `ISecurityContextFactory`
(the seam in `Curl.Protocol.Abstractions`) for the first token of a context for `HTTP` on the
URL's host, or the service its `NegotiateOptions` name (`--service-name`, or
`--proxy-service-name` for a proxy), with the `--delegation` level (ADR-0188); the router passes it to SSPI Negotiate for `always` only
(with mutual authentication) and drops it elsewhere on Windows, as curl's `spnego_sspi.c` does (BL-6273). The production factory is `RoutingSecurityContextFactory`: on Windows
`SystemSecurityContextFactory` (the BCL's `NegotiateAuthentication`, SSPI), with Negotiate
wrapped in `SspiNegotiateSecurityContext` so a token that falls back to NTLM counts as no
credentials, as curl's SSPI gets `SEC_E_NO_CREDENTIALS`; elsewhere the system GSS-API through
the same factory with the default credentials, falling back (`FallbackSecurityContext`) to
`HandBuiltSecurityContextFactory` when it answers `Unsupported`; a `--delegation policy` request
goes the other way, hand-built first and the system GSS-API only when the cache gives the hand-built route
no ticket (ADR-1554, ADR-2038): a cache type it does not read (it reads `FILE:`, `DIR:`, `KCM:` and `KEYRING:`, ADR-1578), an empty one, or an expired or missing ticket. The hand-built route is SPNEGO
(`SpnegoInitialToken`, `SpnegoNegotiationResponse`) over `Curl.Kerberos.UnitLibrary`'s
`KerberosGssContext`, with the service ticket from `KerberosServiceTicketSource` (the default
credential cache, else a TGS exchange). This library references `Curl.Kerberos.UnitLibrary`
and `Curl.Ntlm.UnitLibrary`. A context that needs another leg is kept, keyed by the value its
token made, until a 401 continues it (ADR-0227) or `EndAuthorization` disposes of it unstepped
because the response was not a challenge: the acceptor's final token in a 2xx is not checked,
as curl 8.21.0 reads `WWW-Authenticate` only on a 401 (ADR-0248).

NTLM (BL-526, ADR-0142, ADR-0181): `RankedHttpAuthenticator` hands an NTLM pick, and `--ntlm`
before any challenge, to `NtlmHttpAuthenticator`, both on the first call and through
`ContinueAuthorizationAsync` for a 401 to a request that already sent a credential. It sends
Type 1, then Type 3 for the server's Type 2 from a fresh context stepped through Type 1 (no
context is kept between legs), and nothing after Type 3. The router gives SSPI on Windows and
`HandBuiltNtlmSecurityContext` (curl's own NTLM, over `Curl.Ntlm`'s `NtlmChallengeAnswerer`)
elsewhere; a Type 2 the context cannot answer throws `HttpAuthenticationFailedException`
(exit 94) where the SSPI build is matched (the constructor's `matchesSspiBuild`, set on
Windows by `EngineComposition`) unless the context is `HandBuiltNtlmSecurityContext` (a run that
answers NTLM with curl's own context is the non-SSPI build, BL-1999), and sends nothing elsewhere, except that a Type 3
past curl's 1024-byte buffer (the hand-built context's `Refused`) fails with exit 100,
"user + domain + hostname too big for NTLM" (BL-849), or "incoming NTLM message too big" when the context's `AnswerRefusedBecause` says the responses alone overflowed it (BL-1128).
A proxy's request (`HttpAuthRequest.IsProxy`, its URL the proxy's own) is answered on the same
terms: `--proxy-ntlm` and `--proxy-negotiate` for a `407` as `--ntlm` and `--negotiate` for a
401, for `HTTP` on the proxy's host (ADR-0270, BL-604).
Message protection (BL-851, ADR-0183): an established context wraps and unwraps
(`ISecurityContext.Wrap`/`Unwrap`) - the BCL's on the system route, `KerberosGssContext`'s on
the hand-built Kerberos route; curl's own NTLM throws `NotSupportedException`, and an unfinished
context `InvalidOperationException`. SSPI's NTLM needs `SecurityContextRequest.MessageProtection`
to negotiate the keys. SASL exchanges are awaited (`GetInitialResponseAsync`, `RespondAsync`).
SASL GSSAPI (BL-538, ADR-0184, ADR-1643): `SaslAuthenticator`, given an `ISecurityContextFactory`,
answers it on one `SecurityContextSaslExchange` per exchange, for the SASL service on the
URL's host: raw Kerberos tokens until established, then the
wrapped RFC 4752 security-layer answer (no layer, size 0, `--sasl-authzid`). An offer curl
cannot answer gives `null` with `CancelReason` set to curl's `GSSAPI handshake failure (...)`
line, worded as the SSPI or GSS-API build per `SaslAuthenticator.WordsGssapiFailuresAsSspi`
(BL-1336). Off Windows a user with a password gets GSSAPI only when `RequiredMechanism` is GSSAPI (curl 8.24.0). Without a factory
it stays not offered; the production composition (`EngineComposition`) passes one for IMAP, POP3 and SMTP (BL-852).
Tests fake the seam with `ScriptedSecurityContext` and run the hand-built route against
`Curl.Kerberos.UnitTests`' `FakeKdc` and `FakeGssAcceptor`, linked into the test project.

AWS Signature Version 4 (BL-628, ADR-0178): `AwsSigV4Signer` signs an `AwsSigV4Request`
into an `AwsSigV4SigningResult` (header lines, or curl's exit code and message) exactly as
curl 8.21.0's `http_aws_sigv4.c`, quirks included (the S3 path as 8.24.0 signs it, BL-7151); `AwsSigV4Scope` parses `--aws-sigv4`,
`AwsSigV4Headers` and `AwsSigV4UriEncoding` canonicalize. `EngineComposition` puts `AwsSigV4HttpAuthenticator`
(in `Curl.Engine.UnitLibrary`) in front of every HTTP transfer's authenticator; it signs a
request with an `AwsSigV4Signer` only when `--aws-sigv4` is given (`HttpAuthRequest.AwsSigV4`
set) and passes every other request to the other schemes (BL-629).

Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`
so the tests in the matching `.UnitTests` project can drive this code from a
recorded byte stream with no network.

Diagnostic log (BL-923, ADR-0339): `RankedHttpAuthenticator`, `DigestAuthenticator`, `NtlmHttpAuthenticator`,
`SaslAuthenticator`, `RoutingSecurityContextFactory`, `NegotiateHttpAuthenticator`, `HandBuiltSecurityContextFactory`,
`AwsSigV4Signer` and `NetrcFile.Find` (BL-1151) take an optional `IDiagnosticLog` and write their
choices through `AuthDiagnosticLog` (component `auth`), by scheme, mechanism and status name only, never a
credential or token byte: the netrc entry matched by host and login and the SigV4 scope at `info`, each
Negotiate round and the hand-built context chosen at `verbose`, a failed Negotiate context at `warning`.
