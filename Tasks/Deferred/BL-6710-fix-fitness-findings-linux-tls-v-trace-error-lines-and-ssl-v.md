---
id: BL-6710
title: Fix fitness findings: Linux TLS -v trace, error lines and ssl_verify_result differ from OpenSSL curl (STD-449, 450, 451, 452, re-fix STD-400, 401)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/OpenSslTrustText.cs, CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHandshakeText.cs, Transfer/Networking/Curl.Networking.UnitLibrary, CommandLine/Output/Curl.Output.UnitTests/VerboseTransferEventWriterOpenSslTlsTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification*.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Security/Kerberos/Curl.Kerberos.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary/NegotiateFailureRecordingTransferEvents.cs, CommandLine/Output/Curl.Output.UnitLibrary/OpenSslMessageText.cs, CommandLine/Output/Curl.Output.UnitTests/OpenSslTrustTextTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/TlsTrustEvent.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientSettings.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientSettings.cs, Security/Tls/Curl.Tls.UnitTests/OcspStaplingHandshakeTests.cs, Transfer/Networking/Curl.Networking.UnitTests, Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateFailureLines.cs, Security/Authentication/Curl.Authentication.UnitLibrary/HandBuiltKerberosSecurityContext.cs, Security/Authentication/Curl.Authentication.UnitLibrary/KerberosServiceTicketSource.cs, Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateHttpAuthenticator.cs, Security/Authentication/Curl.Authentication.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/SecurityContextStep.cs, Security/Kerberos/Curl.Kerberos.UnitTests, Security/Authentication/Curl.Authentication.UnitLibrary/FailureMessageProbingSecurityContext.cs, Security/Authentication/Curl.Authentication.UnitLibrary/RoutingSecurityContextFactory.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/SecurityContextStepTests.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13RecordLayer.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientConnection.cs, Security/Tls/Curl.Tls.UnitTests/Tls13PostHandshakeAuthenticationTests.cs, Documentation/Planning/Decisions/ADR-1626-off-windows-negotiate-asks-the-hand-built-route-for-the-words-of-a-failed-first-step.md, Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-12-10
completed:
---
# BL-6710 â€” Fix fitness findings: Linux TLS -v trace, error lines and ssl_verify_result differ from OpenSSL curl (STD-449, 450, 451, 452, re-fix STD-400, 401)

## Goal

Findings STD-449, STD-450, STD-451, STD-452, STD-400, STD-401 from the outside fitness review of 2026-12-10T2143 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

### STD-449: Linux -v omits the *  CRLfile: <file> trust-anchor line and prints an extra Certificate level 1 when the CRL check fails

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS verbose output, `--crlfile` · **Platform:** Linux
- **Repro:** `openssl s_server -accept 22509 -www -quiet -cert rev.pem -key rev.key` (a leaf revoked in `rev.crl.pem`); `curl -v -s -o /dev/null --cacert ca.pem --crlfile rev.crl.pem https://localhost:22509/` (exit 60 in both).
- **Expected (curl 8.18 and 8.23.0):** after `*   CAfile: ca.pem` comes `*  CRLfile: rev.crl.pem`; the `Server certificate:` block has only `Certificate level 0`.
- **Actual:** no `CRLfile:` line; both `Certificate level 0` and `Certificate level 1` are printed. A wrong-CA failure correctly prints only level 0.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/OpenSslTrustText.cs`, `TrustAnchorSources` (no CRL entry); the level list in `OpenSslHandshakeText.cs` should list only the chain OpenSSL has at a revocation failure.
- **Acceptance check:** the repro's `-v` has `*  CRLfile: rev.crl.pem` right after the CAfile line, and exactly one `Certificate level` line.

### STD-450: Linux -v never prints the 5-byte TLS record-header lines } [5 bytes data] / { [5 bytes data]

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS verbose output · **Platform:** Linux
- **Repro:** `openssl s_server -accept 22501 -www -quiet -cert leaf.pem -key leaf.key`; `curl -v -s -o /dev/null --cacert ca.pem https://localhost:22501/ 2>&1 | grep -c '\[5 bytes data\]'`.
- **Expected (curl 8.18 and 8.23.0):** `4` — before `Client hello (1)`, before `Server hello (2)`, before `> GET / HTTP/1.1`, and before the first `Newsession Ticket (4)`.
- **Actual:** `0` (13 `[N bytes data]` lines against curl's 17).
- **Likely location:** the OpenSSL-dialect TLS trace in `Transfer/Networking/Curl.Networking.UnitLibrary/` and `VerboseTransferEventWriter`. The unit test `VerboseTransferEventWriterOpenSslTlsTests.cs` (lines 66–107) expects these lines, so the networking layer probably does not raise the record-header events in the real binary.
- **Acceptance check:** the repro prints `4`, at the same positions as curl 8.23.0.

### STD-451: Linux -v omits curl's * <error> line for client-certificate, key, CA-file and CRL-file load failures; a bad CA or CRL file also loses the ALPN and Client hello lines

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS verbose output · **Platform:** Linux
- **Server:** `openssl s_server -accept 22502 -www -quiet -cert leaf.pem -key leaf.key -Verify 1 -CAfile ca.pem`.
- **Repro:** `curl -v -sS -m5 -o /dev/null --cacert ca.pem <opts> https://localhost:22502/` with each of: `--cert cli.pem --key leaf.key` (exit 43); `--cert cli.pem --key cli-enc.key --pass wrong` (43); `--cert nocert.pem` (58); `--cacert leaf.key` in place of the CA (77); `--crlfile leaf.key` (82).
- **Expected (curl 8.18 and 8.23.0):** e.g. `* unable to set private key file: 'leaf.key' type PEM`, `* closing connection #0`, `curl: (43) unable to set private key file: 'leaf.key' type PEM`; `* could not load PEM client certificate from …` for 58. For a bad CA or CRL file: `* ALPN: curl offers h2,http/1.1`, `* TLSv1.3 (OUT), TLS handshake, Client hello (1):`, `* SSL Trust Anchors:`, then `* error adding trust anchors from file: leaf.key` (or `* error loading CRL file: …`), no `CAfile:` line, and the block repeats once per address tried.
- **Actual:** only `* closing connection #0` and the `curl: (NN)` line. For a bad CA or CRL file: `* SSL Trust Anchors:` and `*   CAfile: leaf.key`, with no ALPN, Client hello or error line. Exit codes and the final line match.
- **Likely location:** where TLS setup failures are raised (`Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification*.cs`, client-certificate loading, `TlsFailureMessages.cs`): curl's `failf` also writes the message as a `* ` line. The same mechanism likely explains the missing lines still open under STD-401.
- **Acceptance check:** each repro's `-v` stderr, without the resolve and connect lines, equals curl 8.23.0's.

### STD-452: Linux HTTP Negotiate: GSS error lines differ from curl 8.23.0, and the port never calls gss_acquire_cred / never removes NTLMSSP from SPNEGO's mechanisms

- **Severity:** Low · **Confidence:** Confirmed for the messages; Probable (from curl's source) for the mechanism difference · **Area:** HTTP Negotiate (Kerberos) · **Platform:** Linux
- **Servers:** `curlreview/krb5-kdc:1` (realm TEST.LOCAL, KDC published on 22088) and `curlreview/apache-gssapi:1` (`/negotiate/`, published on 22080), on one Docker network as in the review workspace's `docker/apache-gssapi/README.md`. Client `krb5.conf` with `kdc = 127.0.0.1:22088`; ticket from `kinit test` (password `test`).
- **Repro:**
  - (a) `KRB5CCNAME=FILE:/tmp/none curl -sS -v --resolve web.test.local:22080:127.0.0.1 --negotiate -u : http://web.test.local:22080/negotiate/ -o /dev/null`
  - (b) valid ticket, `--service-name bogus`, same URL.
  - (c) valid ticket, `-L` on `http://web.test.local:22080/negotiate` (301 to `/negotiate/` on the reused connection).
- **Expected (curl 8.23.0):** (a) `* gss_acquire_cred() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. No Kerberos credentials available (default cache: FILE:/tmp/none).` twice, then 401. (b) `* gss_init_sec_context() failed: Server bogus/web.test.local@TEST.LOCAL not found in Kerberos database.`, then 401. (c) `* Curl_output_negotiate, no persistent authentication: cleanup existing context` before the second request (8.18 prints it too).
- **Actual:** (a) `* gss_init_sec_context() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. SPNEGO cannot find mechanisms to negotiate.` (the 8.18 wording). (b) `* gss_init_sec_context() failed: Unspecified GSS failure.  Minor code may provide more information.` (c) the cleanup line is missing. HTTP and exit codes match 8.23.0.
- **Behaviour note:** curl 8.23.0 (`lib/vauth/spnego_gssapi.c`, `HAVE_GSS_SET_NEG_MECHS`) acquires default credentials and calls `gss_set_neg_mechs` to exclude NTLMSSP (OID 1.3.6.1.4.1.311.2.2.10). With gss-ntlmssp installed, the port's SPNEGO could negotiate NTLM where curl would not (not tested).
- **Likely location:** `Security/Kerberos/Curl.Kerberos.UnitLibrary/` (SPNEGO context) and `Transfer/Engine/Curl.Engine.UnitLibrary/NegotiateFailureRecordingTransferEvents.cs`; for (c) see curl `lib/http_negotiate.c`.
- **Acceptance check:** (a), (b) and (c) produce 8.23.0's lines exactly; a unit test asserts that the SPNEGO mechanism set excludes the NTLMSSP OID.

### STD-400 (PARTLY FIXED): Linux %{ssl_verify_result} is 0 when the server ends the handshake with an alert before verification; curl reports 1

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS write-out · **Platform:** Linux
- **Fixed part:** a junk, empty, directory or DER `--cacert` now gives 1.
- **Repro:** (a) `openssl s_server -accept 22501 -www -quiet -cert leaf.pem -key leaf.key` (RSA leaf); `curl -sS -o /dev/null --cacert ca.pem --sigalgs ecdsa_secp256r1_sha256 https://localhost:22501/ -w 'vr=%{ssl_verify_result}\n'`. (b) `openssl s_server … -status_file /dev/null`; `curl -sS -o /dev/null --cacert ca.pem --cert-status https://localhost:<p>/ -w 'vr=%{ssl_verify_result}\n'` (exit 35, `tlsv1 alert internal error`).
- **Expected (curl 8.18 and 8.23.0):** `vr=1` in both.
- **Actual:** `vr=0` in both. When the client fails locally before sending (`--tls13-ciphers` with no usable cipher), the port gives 1; when the server sends an alert it gives 0. (A `--ciphers` mismatch gives 1 without `-v` and 0 with `-v`; that part is STD-434.)
- **Likely location:** the OpenSSL-dialect TLS path in `Transfer/Networking/Curl.Networking.UnitLibrary/` that sets the verify result: record 1 (X509_V_ERR_UNSPECIFIED) whenever the handshake ends before the certificate was verified.
- **Acceptance check:** both repros print `vr=1`.

### STD-401 (PARTLY FIXED): Linux -v TLS trace on a verification failure and after a post-handshake certificate_required alert still differs from curl

- **Severity:** Low · **Confidence:** Confirmed (curl 8.23.0, 2 runs) · **Area:** TLS verbose output · **Platform:** Linux
- **Fixed part:** TLS 1.2 client certificate required and none sent; ALPN and trust-anchor order; TLS 1.3 client certificate CERT verify/Finished; no extra TLS 1.2 IN change-cipher line; close notify; `TLS alert, unknown (628)`.
- **Repro:** `openssl s_server -accept 22501 -www -quiet -cert leaf.pem -key leaf.key`; `curl -v -s -o /dev/null https://localhost:22501/` with a wrong CA (`--cacert other-ca.pem`), and also: a CRL-revoked leaf with `--crlfile`, a host-name mismatch (a certificate that does not name `localhost`), a `--pinnedpubkey sha256//AAAA…` mismatch, `--cert-status` with no staple. Second: a TLS 1.3 server that requests a client certificate after the handshake (post-handshake authentication) when no `--cert` is given (exit 56).
- **Expected (curl 8.23.0):** on the failures, `(IN) CERT verify (15)`, `(IN) Finished (20)`, `(OUT) Change cipher spec (1)` and `(OUT) Finished (20)` lines; `* SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)` (or `certificate revoked (23)`); `* SSL: no alternative certificate subject name matches target hostname 'localhost'` for the mismatch; no `SSL connection using …` line. After the post-handshake alert: `* OpenSSL SSL_read: OpenSSL/x: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0`.
- **Actual:** the port prints `SSL connection using TLSv1.3 / TLS_AES_256_GCM_SHA384 / [blank] / UNDEF`, omits the four handshake lines and the two verify lines (it prints `* OpenSSL verify result: 14` or `17` instead), and omits the `SSL_read` line after the alert.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHandshakeText.cs`, `OpenSslMessageText.cs`, and the failure echo described in STD-451.
- **Acceptance check:** each repro's `-v` stderr equals curl 8.23.0's, ignoring ports.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-449's acceptance check holds on the platforms it names.
- [x] STD-450's acceptance check holds on the platforms it names.
- [x] STD-451's acceptance check holds on the platforms it names.
- [ ] STD-452's acceptance check holds on the platforms it names.
- [x] STD-400's acceptance check holds on the platforms it names.
- [x] STD-401's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured on Linux with curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`) and a linux-x64 publish of the port against `openssl s_server`; after the fix each repro's `-v` differs only by build facts (ClientHello size 1585/1564, curl 8.23's `ECH: result` line, the User-Agent, the s_server body size).
- STD-450: `TlsRecordHeaderTap` (new) reads each 5-byte record header off the hand-built transport (`ConnectionStream` taps); `HandBuiltHandshakeMessageTrace.ObserveRecordHeader` reports a sent header ahead of the messages its record carries, as OpenSSL's message callback does. 4 `[5 bytes data]` lines at curl's positions.
- STD-449: `TlsTrustEvent.CertificateRevocationListFile` gives `*  CRLfile:` after the anchors (both providers). The OpenSSL build now finishes the handshake before it refuses the chain, pin or staple (as curl's does: verify mode NONE, judged after), so the trace has the four closing handshake lines, and an unverified chain lists only the certificates the server sent (one `Certificate level`); a host-name mismatch keeps the full chain, as measured.
- STD-451: `TlsFailureEcho` now echoes a setup failure (43, 58, 77, 82) in the OpenSSL build too; a `--cacert`/`--crlfile` that does not load fails after the ClientHello is out (ALPN, header, hello, trust, error, trust, error; vr=1), `TrustAnchorsFailedToLoad` naming no CAfile.
- STD-400: already fixed by BL-6691; both repros print `vr=1` against OpenSSL 3.5.5 s_server (8.23's bundled OpenSSL 4.1.1 s_server ends 400b differently, an environment difference).
- STD-401: wrong CA, revoked leaf, host-name mismatch, pin mismatch and `--cert-status` with no staple now match (`Curl.Tls`: `DefersCertificateStatusRejection` lets the handshake finish; exit 91 with `No OCSP response received` written). NOT done: the `OpenSSL SSL_read: ... tlsv13 alert certificate required` line after a post-handshake client-certificate request; the `s_server` `/renegcert` path hung both real curl and the port in this setup, so it is unmeasured.
- First claim: STD-452 (Negotiate GSS lines, cleanup line, SPNEGO without NTLMSSP) not attempted: Kerberos work too large for this task; needs the krb5 KDC and Apache GSSAPI containers.
- First claim: no ADR, every change matched measured curl. Second claim: ADR-1626 (the hand-built route words a failed system GSS-API first step).
- Gates (cobertura from each project's fast tests): every member of HandBuiltTlsProvider.cs, HandBuiltHandshakeMessageTrace.cs, TlsRecordHeaderTap.cs, TlsFailureEcho.cs, ConnectionStream.cs, HandBuiltCertificateVerifier.cs and SslStreamTlsProvider.cs at 100% line and branch, complexity <= 10 (highest: AuthenticateWithAsync 10, ObserveRecordHeader 10, ReportFailedHandshake 10, IsEchoed 10; PrepareTrust split to 8 + WithoutTrustAnchors 4). Tls12/Tls13 CheckCertificateStatus 100%/100% cc 6; OpenSslTrustText all members 100%/100% (Lines cc 6, RevocationListLines cc 2).
- Tests: Networking 5821 passed, Tls 1386, Output 956, Protocol.Abstractions 1941, Engine 3483; all green.
- Second claim (2026-12-11), measured with curl 8.23.0 (`i81b4u/byo-curl:8.23.0-2026120101`, OpenSSL 4.1.1, MIT krb5 1.22.3) and a linux-x64 publish of the port, both in containers on one private Docker network with `curlreview/krb5-kdc:1`, `curlreview/apache-gssapi:1` and, for post-handshake authentication, the Apache image with `mod_ssl` and `<Location /pha> SSLVerifyClient require` (TLS 1.3 PHA, no `--cert`, `-k`).
- STD-401 remainder DONE: the port never traced its post-handshake answer and let the server's alert escape as "Failure when receiving data from the peer". `Tls13RecordLayer` now hands each post-handshake flight to the connection, which tells the observer one message at a time (`(OUT) Certificate (11)` 40 bytes, `(OUT) Finished (20)` 52 bytes); `HandBuiltTlsConnection` fails a read a fatal server alert ends with `TlsFailureMessages.OpenSslHandBuiltAlertReadFailure` (`OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0`) and writes it under `-v` right after the alert line, as curl's failf does (a warning alert, unmeasured, still escapes). The port's PHA `-v` now equals curl 8.23.0's line for line, but for the OpenSSL version in the text (curl's is its bundled 4.1.1; the port keeps 3.5.5 as everywhere else).
- STD-452 (a) and (b) DONE: `SecurityContextStep.MechanismMessage` (new) carries MIT's minor message; the hand-built context sets it for a missing default cache (`No Kerberos credentials available (default cache: X)`, X from `KerberosServiceTicketSource.DefaultCacheName`) and for `KDC_ERR_S_PRINCIPAL_UNKNOWN` (`Server service/host@REALM not found in Kerberos database`, from `KerberosKdcException.ServerPrincipal`, the KRB-ERROR's sname and realm). Off Windows the system GSS-API route answers first and the BCL gives no minor text, so `FailureMessageProbingSecurityContext` asks the hand-built route for the words of a failed first step (ADR-1626). `NegotiateFailureLines` words a step with a message as 8.23.0 does: `gss_acquire_cred() failed: <major>. <minor>. ` for no credentials, `gss_init_sec_context() failed: <minor>. ` otherwise (`Curl_gss_log_error` drops a `GSS_S_FAILURE` major). Both repros now print 8.23.0's lines exactly, twice, then 401. Also measured: an empty cache file (`Bad format in credentials cache`) and an expired ticket (`gss_init_sec_context() failed: Ticket expired.`) - these keep the generic text (unmeasured wording paths not in the finding).
- STD-452 NTLMSSP: the hand-built SPNEGO offers Kerberos V5 alone (`SpnegoMechanism.MitKerberosMechanismTypes`); `HandBuiltSecurityContextFactoryTests.Negotiate_FirstToken_OffersNoNtlmssp` asserts the first token's mechanism set excludes 1.3.6.1.4.1.311.2.2.10.
- STD-452 (c) NOT done, split off as BL-6730: the `Curl_output_negotiate, no persistent authentication: cleanup existing context` line needs per-connection Negotiate state (curl's DONE/SUCC/noauthpersist, Persistent-Auth) the HTTP handler does not keep; BL-6730 holds the finding verbatim, curl's logic and the measurement. So STD-452's criterion stays unticked and the task goes to Deferred (ADR-1155: a second claim does not go back to Backlog).
- Gates (cobertura, `--collect:Code Coverage;Format=cobertura`, each project's fast tests): every added or changed member 100% line and branch: FailureMessageProbingSecurityContext (NextTokenAsync MoveNext cc 4, LacksWords 6, WithProbedWordsAsync 2, Wrap/Unwrap/Dispose/IsCompleted 1), HandBuiltKerberosSecurityContext (InitialStepAsync cc 4, MissingCacheMessage 2, UnknownServerMessage 2), NegotiateFailureLines.For 4 / GssApiLineCarrying 2, NegotiateHttpAuthenticator.ReportFailure 4, RoutingSecurityContextFactory.Create 6, KerberosServiceTicketSource.DefaultCacheName 1, KerberosKdcException.FromErrorMessage 1, Tls13RecordLayer.AnswerCertificateRequestAsync 4, Tls13ClientConnection.ObservePostHandshakeFlight 2, HandBuiltTlsConnection.ReadAsync 4 / OpenSslAlertReadFailure 2, TlsFailureMessages.OpenSslHandBuiltAlertReadFailure 1.
- Tests (second claim): Protocol.Abstractions 1943 passed, Kerberos 816, Authentication 1117, Tls 1387, Networking 5830; all green.

## Log

- 2026-12-10: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 2f6136fc 5bc358b6 7e3be706 fde4f664 0f94f189 0fa6520e 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Backlog. STD-449/450/451/400 fixed and pushed; STD-401's post-handshake certificate_required SSL_read line (needs a PHA server) and STD-452 (Negotiate/SPNEGO, Kerberos containers) remain.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 2f6136fc 5bc358b6 7e3be706 fde4f664 0f94f189 0fa6520e 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Deferred. STD-449/450/451/400/401 fixed; STD-452 (a), (b) and the NTLMSSP check fixed; STD-452 (c), the Negotiate cleanup line on a reused connection, split off as BL-6730 (ADR-1155: no third claim).
