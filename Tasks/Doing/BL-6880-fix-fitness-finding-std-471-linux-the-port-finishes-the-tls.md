---
id: BL-6880
title: Fix fitness finding STD-471: Linux: the port finishes the TLS handshake with a server whose certificate fails verification, sending its client certificate first; curl 8.24.0 aborts inside the handshake with an alert
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.CaCertificates.cs, CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHandshakeText.cs]
requirement: none
created: 2026-12-18
completed:
---
# BL-6880 â€” Fix fitness finding STD-471: Linux: the port finishes the TLS handshake with a server whose certificate fails verification, sending its client certificate first; curl 8.24.0 aborts inside the handshake with an alert

## Goal

STD-471 from the outside fitness review of 2026-12-18T1524 no longer reproduces: Linux: the port finishes the TLS handshake with a server whose certificate fails verification, sending its client certificate first; curl 8.24.0 aborts inside the handshake with an alert. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (TLS 1.3 and TLS 1.2, twice each, against both 8.24.0 builds) · **Area:** TLS certificate verification, client certificates · **Platform:** Linux
- **Server:** `openssl s_server -accept P -www -cert leaf.pem -key leaf.key -cert_chain int.pem -verify 1 -CAfile root.pem` (add `-tls1_2` for TLS 1.2). The leaf is for `localhost`, issued by an intermediate under a test root. `other-ca.pem` is an unrelated CA. `cli.pem`/`cli.key` is a client certificate issued by the test root.
- **Repro:**
  1. `curl -sS -o /dev/null --cacert other-ca.pem --cert cli.pem --key cli.key https://localhost:P/`, then read the server's log.
  2. `curl -v -sS -o /dev/null --cacert other-ca.pem https://localhost:P/`
  3. The same with an expired leaf, and with a revoked leaf plus `--crlfile`.
- **Expected (curl 8.24.0 in `curlimages/curl:8.24.0`, OpenSSL 3.5.10, and in `i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1):** the client stops after the server's Certificate message and sends `* TLSv1.3 (OUT), TLS alert, unknown CA (560):` (`certificate expired (557)` for an expired leaf, `certificate revoked (556)` for a revoked one). The server logs `tlsv1 alert unknown ca … SSL alert number 48` and never receives a client certificate. `-v` shows no `CERT verify`, `Finished`, `SSL connection using` or `Server certificate:` lines, then `* SSL certificate problem: unable to get local issuer certificate`; the last line is `curl: (60) SSL certificate problem: unable to get local issuer certificate`.
- **Actual:** the handshake completes: `(IN) CERT verify`, `(IN) Finished`, `(OUT) Change cipher spec`, `(OUT) Finished`, `SSL connection using TLSv1.3 / …`, the `Server certificate:` block and `* OpenSSL verify result: 14`. The server logs `depth=0 CN=r1 client  verify return:1`: the port sent its client certificate to a server it then rejects. The last line is `curl: (60) SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)`. Exit 60 and `%{ssl_verify_result}` match. The same text difference shows for LDAPS and LDAP StartTLS (exit 60 and 64), IMAP STARTTLS, `--ca-native` and `--proxy-cacert`. WSL curl 8.18 and curl 8.23.0 behaved like the port, so this is an 8.24.0 change.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs` and `ServerCertificateVerification.CaCertificates.cs` (the `"SSL certificate OpenSSL verify result: … (N)"` refusal texts): verification runs after the handshake instead of when the server's Certificate message arrives. Also `CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHandshakeText.cs`.
- **Acceptance check:** on Linux, repro 1 leaves the server log without `depth=0 CN=r1 client` and with `alert unknown ca`; repro 2 shows `(OUT), TLS alert, unknown CA (560)` right after the server's `Certificate (11)` line; both end with `curl: (60) SSL certificate problem: unable to get local issuer certificate`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] The finding's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
