---
id: BL-6911
title: Fix fitness findings: Linux TLS -v order, certificate-error precedence and trace-dependent errors differ from curl 8.24.0 (STD-499, 512, re-fix STD-434)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/OpenSslTrustText.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6911 - Fix fitness findings: Linux TLS -v order, certificate-error precedence and trace-dependent errors differ from curl 8.24.0 (STD-499, 512, re-fix STD-434)

## Goal

Findings STD-499, STD-512, STD-434 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

Carried over from the review of 2026-12-10T2143: STD-434 (the earlier fix BL-6691 (Done 2026-12-11) did not hold or did not go far enough). Read that task's Notes first.

The findings, verbatim:

### STD-499: Linux `-v` prints `* Cipher selection:` and `* TLS 1.3 cipher selection:` after the ALPN and Client hello lines; curl 8.24.0 prints them first

- **Severity:** Low · **Confidence:** Confirmed (4 cases) · **Area:** TLS `-v` · **Platform:** Linux
- **Repro:** `curl -v -sS -o /dev/null --cacert root.pem --tls-max 1.2 --ciphers AES128-SHA https://localhost:P/` (an `openssl s_server`); also `--tls13-ciphers TLS_AES_128_GCM_SHA256`, and `--tls13-ciphers TLS_AES_128_CCM_8_SHA256` alone.
- **Expected (curlimages and byo-curl 8.24.0):** `* Cipher selection: AES128-SHA` right after `Trying …`, before `* ALPN: curl offers h2,http/1.1`. In the CCM_8-only case also `} [5 bytes data]` before the internal-error alert and `* TLS connect error: error:0A0000B5:SSL routines::no ciphers available` before `closing connection`.
- **Actual:** the selection line comes after `Client hello (1)` (or after the alert); the CCM_8 case lacks the `[5 bytes data]` and `* TLS connect error` lines.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/OpenSslTrustText.cs` and the event order of the hand-built TLS provider.
- **Acceptance check:** the repros' `-v` order equals curl 8.24.0's, ignoring ports and the ClientHello byte count.

### STD-512: Linux TLS certificate errors: wrong precedence and wrong text for a self-signed server certificate

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS on Linux (seen through gophers and FTPS; `https://` behaves the same) · **Platform:** Linux
- **Server:** `curlreview/geomyidae:1` (self-signed certificate, CN=localhost) as `r4-geo` on a Docker network; also `curlreview/vsftpd:1` with `FTPS=required`.
- **Repro:**
  1. `curl -sS gophers://r4-geo:70/0/hello.txt` (the name does not match the certificate)
  2. `curl -sS --connect-to localhost:70:r4-geo:70 gophers://localhost:70/0/hello.txt` (the name matches)
- **Expected (byo-curl 8.24.0, curlimages 8.24.0):** both print `curl: (60) SSL certificate problem: self-signed certificate`: curl reports the chain problem before the host name.
- **Actual:** 1: `curl: (60) SSL: no alternative certificate subject name matches target hostname 'r4-geo'`. 2: `curl: (60) SSL certificate OpenSSL verify result: self-signed certificate (18)`. The same for `ftp://… --ssl-reqd` and `https://localhost/`. Exit 60 matches.
- **Likely location:** the Linux certificate-verification error mapping (`Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs`): check the chain before the host name, and use curl's `SSL certificate problem: %s` text.
- **Acceptance check:** both repros print `curl: (60) SSL certificate problem: self-signed certificate`.

### STD-434 (PARTLY FIXED): Linux: `-v` or `--trace` still changes the TLS error text for server-side failures

- **Severity:** Low (was Medium; the cipher-list and `%{ssl_verify_result}` parts are fixed) · **Confidence:** Confirmed (twice) · **Area:** TLS · **Platform:** Linux
- **Server:** (1) a Python TLS mock that answers the ClientHello with a fatal alert 44 (`certificate_revoked`); (2) a server that answers plain HTTP on a TLS port; (3) a mock that sends a truncated handshake record.
- **Repro:** `curl -sS -k https://localhost:P/` against each, then the same with `-v` and with `--trace-ascii /dev/null`.
- **Expected (curl 8.24.0, curlimages and byo-curl):** the same error text with and without tracing: (1) `error:0A000414:SSL routines::ssl/tls alert certificate revoked`; (2) `wrong version number`; (3) under `-v` the line `* TLSv1.3 (OUT), TLS alert, decode error (562):`.
- **Actual:** without tracing the port matches. With `-v` or `--trace-ascii`: (1) `…::sslv3 alert certificate revoked`; (2) `error:0A0003F2 … sslv3 alert unexpected message`; (3) the `decode error (562)` line is missing. Exit codes match.
- **Likely location:** the TLS provider choice in `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs` and `HandBuiltTlsProvider*`: the provider used when tracing maps alerts and record errors differently.
- **Acceptance check:** each repro prints the same error text with and without `-v`/`--trace-ascii`, and (3) shows `decode error (562)` under `-v`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-499's acceptance check holds on the platforms it names.
- [x] STD-512's acceptance check holds on the platforms it names.
- [x] STD-434's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

- STD-512: already fixed before this task by BL-6880 and BL-6918 (ADR-1661, ADR-1666): measured curl 8.24.0 (`curlimages/curl:8.24.0`, openssl s_server with a self-signed CN=localhost certificate) prints `SSL certificate problem: self-signed certificate` for both a host name that does not match and one that does; Curl's OpenSSL build gives the same text in `SslStreamTlsProviderTests` (`...ReportsWhatTheBuildChecksFirst`, `...ReportsVerifyResult18`) and `HandBuiltTlsProviderTests` (self-signed chain). No further change.
- STD-499: curl 8.24.0 writes `Cipher selection` / `TLS 1.3 cipher selection` right after `Trying`, before `ALPN: curl offers`; the hand-built trace now reports them as info lines ahead of the ALPN offer and holds the trust without them. The alert sent in place of the hello (`--tls13-ciphers TLS_AES_128_CCM_8_SHA256` alone, `--tls-max 1.1`) is traced behind its record header (`} [5 bytes data]`) and its `TLS connect error:` text is echoed after the trust anchors.
- STD-434: measured every alert 10 to 120 against curl 8.24.0 (OpenSSL 3.5.10): alerts 10 to 47 read `ssl/tls alert ...`, not `sslv3 alert ...`; an HTTP reply on a TLS port is `wrong version number` with no alert traced; a transport closing inside a record header, a record or a handshake message traces `TLSv1.3 (OUT), TLS alert, decode error (562)` before `unexpected eof while reading`; an unknown record type or application data before the handshake ends traces `TLSv1.2 (OUT), TLS alert, unexpected message (522)` (no header line) and says `unexpected message`; an empty ServerHello traces the decode_error and says `length mismatch`. All now match (ADR-1672). Curl.Tls gained `ReceivedRecordOfAnotherMajorVersion` and `ClosedInsideRecordOrMessage` on `TlsHandshakeFailure`.
- Not changed, seen while measuring: a server's `certificate_expired` alert (45) is curl exit 60 (`SSL certificate verification failed`) in curl 8.24.0; the hand-built client still reports exit 35 for it.
- Tests: `HandBuiltTlsProviderTests.FitnessStd434Std499.cs`, `HandBuiltHandshakeMessageTraceSentAlertTests`, `TlsFailureMessagesTests.HandBuilt` (Curl.Networking.UnitTests) and `Tls12ClientConnectionTests`, `Tls13ClientConnectionTests` (Curl.Tls.UnitTests). Both builds are reached through the `OpenSslBuild` / `SchannelBuild` flags; only Curl's own text is pinned, never OpenSSL error codes beyond the ones OpenSSL's reason numbers fix (reason code is part of the printed text).

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: f80a6b0a ff074d80 714628e7 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. STD-512 already fixed by BL-6918; STD-434 and STD-499 fixed in the hand-built OpenSSL trace (ADR-1672)
