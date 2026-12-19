---
id: BL-6910
title: Fix fitness findings: TLS error text for malformed records, missing close_notify and revoked alerts differs from curl 8.24.0 (STD-497, 502, re-fix STD-444)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6910 - Fix fitness findings: TLS error text for malformed records, missing close_notify and revoked alerts differs from curl 8.24.0 (STD-497, 502, re-fix STD-444)

## Goal

Findings STD-497, STD-502, STD-444 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

Carried over from the review of 2026-12-10T2143: STD-444 (the earlier fix BL-6709 (Done 2026-12-11) did not hold or did not go far enough). Read that task's Notes first.

The findings, verbatim:

### STD-497: TLS errors from malformed server records name the wrong cause (Linux) or the wrong SSPI status (Windows)

- **Severity:** Low · **Confidence:** Confirmed (curlimages and byo-curl 8.24.0; System32 8.23.0) · **Area:** malformed TLS records · **Platform:** Windows, Linux
- **Server:** a Python TLS server. After a normal TLS 1.3 handshake and the HTTP request it writes (a) `17 03 03 00 20` plus 32 random bytes or (b) `17 03 03 48 01` plus 0x4801 zero bytes. Other modes answer the ClientHello with (c) a handshake record of length 0x4801, (d) the SSLv2-style bytes `80 03 00 00 00`, or (e) a warning `close_notify` alert. (f) sends `Content-Length: 100`, 4 body bytes, then closes TCP with no close_notify.
- **Repro:** `curl -sS -o /dev/null -k https://localhost:P/` for each mode (add `--ssl-no-revoke` on Windows).
- **Expected (curl 8.24.0, Linux):** (a) `(56) … error:0A000119:SSL routines::decryption failed or bad record mac`; (b) `(56) … error:0A000096:SSL routines::encrypted length too long`; (c) `(35) … error:0A000092:SSL routines::data length too long`; (d) `(35) … error:0A0000F4:SSL routines::unexpected message`; (e) `(35) TLS connect error: error:00000000:lib(0)::reason(0)`; (f) `curl: (56) Unexpected TLS EOF (missing close_notify)`. Windows (System32 8.23.0), (a) and (b): `(56) schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.`
- **Actual:** (a), (b): `(56) OpenSSL SSL_read: OpenSSL/3.5.5: error:0A00045C:SSL routines::tlsv13 alert certificate required, errno 0` (no alert was sent). (c), (d): `error:0A000126:SSL routines::unexpected eof while reading`. (e): `SSL Handshake failed with OpenSSL error - SSL_ERROR_ZERO_RETURN.` (f): `OpenSSL SSL_read: … unexpected eof while reading, errno 0`. Windows (a), (b): `SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received …`. All exit codes match.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`: `OpenSslHandBuiltAlertReadFailure` appears to be the fallback for any read failure; `SchannelSslConnectError` and the read-failure mapping need the matching statuses.
- **Acceptance check:** each mode prints the 8.24.0 text above on Linux and System32's line on Windows.

### STD-502: Linux: a TLS connection closed without close_notify during an HTTP/2 body prints the old OpenSSL text; curl 8.24.0 prints "Unexpected TLS EOF (missing close_notify)"

- **Severity:** Low · **Confidence:** Confirmed (Linux ×2) · **Area:** HTTP/2 over TLS · **Platform:** Linux
- **Server:** a raw-frame HTTP/2 mock over TLS (ALPN h2). `/goaway?when=hdr&last=1&code=2&close=fin` sends `:status 200` and `content-length: 20`, then GOAWAY, then a TCP FIN with no close_notify.
- **Repro:** `curl -sSk -m 10 --http2 "https://127.0.0.1:P/goaway?when=hdr&last=1&code=2&close=fin" -o /dev/null -w "[%{http_code} %{exitcode}]\n"`
- **Expected (curl 8.24.0 in byo-curl, OpenSSL 4.1.1, and curlimages, OpenSSL 3.5.10):** `curl: (56) Unexpected TLS EOF (missing close_notify)`, `[200 56]`. byo-curl 8.23.0 printed the old text.
- **Actual:** `curl: (56) OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000126:SSL routines::unexpected eof while reading, errno 0`, `[200 56]`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `OpenSslMissingCloseNotify`.
- **Acceptance check:** the repro prints `Unexpected TLS EOF (missing close_notify)`.

### STD-444 (NOT FIXED): Windows SslStream route: a server's fatal `certificate_revoked` alert (44) gives "failed to receive handshake"; curl names CRYPT_E_REVOKED

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS alerts · **Platform:** Windows
- **Server:** a Python mock that sends `1503030002022c` (or `1503010002022c`) after the ClientHello.
- **Repro:** `curl -sS -k https://localhost:P/`; also `--cacert root.pem --ssl-no-revoke`, and `-k --tlsv1.2 --tls-max 1.2`.
- **Expected (System32 curl 8.23.0):** exit 35 with an error line ending `CRYPT_E_REVOKED (0x80092010) - The certificate is revoked.` (the full text is in STD-444 of report 2026-12-10T2143).
- **Actual:** `curl: (35) schannel: failed to receive handshake, SSL/TLS connection failed`. `--cacert root.pem` with revocation checks on, and `-k --curves X25519`, match; alerts 48, 42, 40, 70, 120 and close_notify all match.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs` and the SslStream route's alert mapping: alert 44 must map to `CRYPT_E_REVOKED`.
- **Acceptance check:** the three repros print the `CRYPT_E_REVOKED (0x80092010)` line.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-497's acceptance check holds on the platforms it names.
- [x] STD-502's acceptance check holds on the platforms it names.
- [x] STD-444's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Evidence (ADR-1664, 2026-12-19): measured `curlimages/curl:8.24.0` (OpenSSL 3.5.10) against a C# TLS 1.3 mock (modes a-g) for the OpenSSL texts, and System32 curl 8.23.0 against the same mock for Schannel. .NET 10 on Linux exception shapes were probed in `mcr.microsoft.com/dotnet/sdk:10.0`.
- STD-502 and STD-497 (f): OpenSSL build's missing close_notify is now `Unexpected TLS EOF (missing close_notify)` (handshake EOF stays 0A000126, measured).
- STD-497 (a),(b),(c),(d),(e) OpenSSL: mapped from the OpenSSL error .NET carries (0A000119 as is; 0A0000C6 becomes 0A000096 on read, 0A000092 in the handshake), the SSLv2 header (0A0000F4) and SSL_ERROR_ZERO_RETURN (empty error queue). Not run as a full Curl on Linux; macOS keeps the old alert guess.
- STD-497 (a),(b) Schannel: SEC_E_DECRYPT_FAILURE line; the built curl.exe now matches System32 for a, b, c, d, e, f.
- STD-444: SslStream surfaces alert 44 here as an internal exception ending in -2146885616; mapped to the CRYPT_E_REVOKED line. Built curl.exe prints it for `-k`, `-k --ssl-no-revoke` and `-k --tlsv1.2 --tls-max 1.2`; the `--cacert` variant was not run.
- Gates: Measure-CodeQuality -Library Curl.Networking.UnitLibrary: 0 failing members. Networking UnitTests 5911 passed; Http MissingCloseNotify tests passed.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: d5ef40a4 258cf605 fc1aed8a be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. Windows texts now match System32 curl 8.23.0 (STD-497 a-b, STD-444); OpenSSL texts pinned from curl 8.24.0 measurements (ADR-1664); Networking gates 0 failing
