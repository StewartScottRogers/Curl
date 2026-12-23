---
id: BL-7129
title: HTTP/3 on Windows: judge a --cacert chain without a revocation check, and word a rejected certificate as curl does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.ServerCertificate.cs, Transfer/Networking/Curl.Networking.UnitTests/QuicDialerExitCodeWordsTests.cs, Transfer/Networking/Curl.Networking.UnitTests/Fakes/QuicTestServer.cs, Transfer/Networking/Curl.Networking.UnitTests/Fakes/QuicTestTlsServer.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.QuicRacing.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3Race.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerHttp3Tests.cs, Hosts/Curl/Curl.Console.UnitTests/ExtensionCertificateCheckOverHttp3Tests.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7129 — HTTP/3 on Windows: judge a --cacert chain without a revocation check, and word a rejected certificate as curl does

## Goal

Over HTTP/3 a server certificate is accepted or rejected, and the rejection worded, as curl 8.24.0 does it.

## Context

Found while measuring BL-7118 and BL-7119, against a .NET `QuicListener` whose certificate a private root signed.

- **Windows, `--http3-only --cacert root.crt`:** curl.se's 8.24.0 (LibreSSL for QUIC) completes the handshake. Curl exits 60 with
  `schannel: the revocation status is unknown`, and completes it with `--ssl-no-revoke`. `QuicDialer` judges the chain as the Schannel
  build does over TCP (ADR-0321), but no Schannel is in curl's QUIC path.
- **A rejected certificate, Windows and Linux:** curl prints no reason, only `QUIC connect to ... failed: SSL peer certificate or SSH remote key was
  not OK`, and its error is `curl: (60) Failed to connect to <host>:<port> after N ms: SSL peer certificate or SSH remote key was not OK`.
  Curl prints the TCP path's reason and gives that as the error. Measured for an unknown issuer only; a wrong host name, an expired
  certificate and `--cert-status` were not. A `--pinnedpubkey` mismatch does print a reason in curl.

ADR-0144 records the older wording.

## Acceptance criteria

- [x] On Windows `--http3-only --cacert` accepts a server certificate from a private root with no revocation endpoint, pinned by a unit test.
- [x] The text for an unknown issuer, a wrong host name and an expired certificate is measured with curl 8.24.0 on Windows and Linux, and Curl's is the same or an ADR says why not.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-23 (session lane 2, commit 12c557c9e9, ADR-1781). Cause: `QuicDialer` judged the certificate by the platform's TCP build, so Windows checked revocation
  over QUIC. With `--cacert` or `-k` it now judges as the OpenSSL build does on every platform; `--crlfile` still refuses a revoked one.
- curl 8.24.0 (Windows LibreSSL, Linux OpenSSL 4.1.1) accepts under `--cacert` a certificate its issuer revoked, never fetching the list.
  Without `--cacert` curl was not measured on a revoked certificate, so the Windows stores still refuse one there.
- Real binaries, 21 certificates on Windows (name constraints, path length, wildcard, expired root and so on) and 8 on Linux: the new build
  accepts none that curl refuses, except under `--cert-status`, which Curl ignores over HTTP/3 before and after this change (own task).
- When both attempts of `--http3` fail, curl gives the QUIC exit code with the TCP message (measured, table in ADR-1781). Curl gave the QUIC
  message; it now gives TCP's.
- Left different, only under `-v` on Linux: `UNDEF` for the signature type on a wrong name or pin (ADR-1781). macOS not measured.
- Checks: solution build 0 warnings; 66076 fast tests passed, 0 failed; Networking integration 19 passed. Gates: every member changed is inside;
  seven other members of `Curl.Networking` and four of the HTTP library are outside and were not touched.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 255039a0 db164f78 c271975f.
- 2026-12-23: Doing -> Done. CI run 51291640321 passed on Windows, Linux and quality; macOS tests are skipped
