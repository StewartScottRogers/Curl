---
id: BL-7040
title: Fix fitness findings STD-497, STD-551: Linux TLS record-error texts and certificate-failure codes differ from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.ChainErrors.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslVerifyResult.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Security/Tls/Curl.Tls.UnitLibrary/OpenSslHandshakeRecordRules.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-27
---
# BL-7040 — Fix fitness findings STD-497, STD-551: Linux TLS record-error texts and certificate-failure codes differ from curl

## Goal

Findings STD-497, STD-551 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The findings, verbatim:

### STD-497 (PARTLY FIXED): Linux: TLS record errors still name the wrong cause, and differ with `-v` (rest of STD-497)

- **Severity:** Low. **Confidence:** Confirmed (more than 3 runs). **Area:** malformed TLS records. **Platform:** Linux.
- **Server:** a TLS mock.
  - After the handshake and the request it sends (a) `17 03 03 00 20` plus 32 random bytes, or (b) `17 03 03 48 01` plus 0x4801 zero bytes.
  - In answer to the ClientHello it sends (c) a handshake record of length 0x4801, (e) a warning `close_notify`, (g) an empty handshake record `16 03 03 00 00`, (h) a one-byte alert record, (i) an alert of level 5, or (j) six warning alerts of type 90.
- **Repro:** `curl -sS -k https://localhost:P/`, then with `-v`.
- **Expected (`curlimages/curl` 8.24.0), same text in both modes:**
  - (a) `(56) … error:0A000119:SSL routines::decryption failed or bad record mac, errno 0` (`byo-curl` 8.24.0, OpenSSL 4, words this one differently)
  - (b) `(56) … error:0A000096:SSL routines::encrypted length too long, errno 0`
  - (c) `(35) … error:0A000092:SSL routines::data length too long`
  - (e) `(35) … error:00000000:lib(0)::reason(0)`
  - (g) `unexpected eof while reading`, (h) `invalid alert`, (i) `unknown alert type`, (j) `too many warn alerts`
- **Actual:** exit codes match.
  - Without `-v`, (a) and (b) say `error:0A000139:SSL routines::record layer failure`; the others match.
  - With `-v`: (a) and (b) say `curl: (56) Failure when receiving data from the peer`; (c) `tlsv1 alert record overflow`; (e) `error:0A0003E8:SSL routines::reason(1000)`; (g) `unexpected message`; (h) `length mismatch`; (i) `ssl/tls alert handshake failure`; (j) `tlsv1 alert user cancelled`.
  - With `-v`, a missing close_notify also lacks the `(OUT), TLS alert, decode error (562)` line.
- **Likely source:** `TlsFailureMessages.cs` (`OpenSslAlertReadFailure`) and the hand-built read path.
- **Acceptance check:** each mode prints `curlimages/curl` 8.24.0's text, with and without `-v`.

### STD-551: Linux: some certificate failures get another exit code or reason

- **Certificates:** `root.pem` signs `int.pem`, which signs the leaf for `localhost` and `127.0.0.1`; `leaf.pem` holds the leaf plus the intermediate, unless stated otherwise.
- **Severity:** Low. **Confidence:** Confirmed (both reference builds). **Area:** certificate verification. **Platform:** Linux.
- **Repro and result** (base command `curl -sS --cacert root.pem https://localhost:P/`):

| Case | Linux reference builds | Port |
|---|---|---|
| Leaf with a damaged signature | `(35) TLS connect error: error:0200008A:rsa routines::invalid padding` | `(60) SSL certificate problem: certificate signature failure` |
| Intermediate with violated name constraints, plus `--crlfile` lacking its CRL | verify result 3, `unable to get certificate CRL` | 47, `permitted subtree violation` |
| Expired intermediate, same `--crlfile` | 3, `unable to get certificate CRL` | 10, `certificate has expired` |
| `--cacert int.pem` (partial chain), path length exceeded | 25, `path length constraint exceeded` | 20, `unable to get local issuer certificate` |
| Origin chain refused inside an HTTPS-proxy tunnel (`-x https://… --proxy-cacert root.pem`) | `(35) TLS connect error: error:00000000:lib(0)::reason(0)` | `(60) SSL certificate problem: unable to get local issuer certificate` |

- **Note:** the last row looks like a curl 8.24.0 defect, and the port's answer is better. It is not in `Known-Upstream-Curl-Defects.md`, so recording it there may be the right fix. The first row may be the same kind of case.
- **Likely source:** `ServerCertificateVerification.ChainErrors.cs`.
- **Acceptance check:** each row matches, or is recorded as a known upstream defect.

**Filing note:** The review itself suspects that the last row (and perhaps the first) is a curl 8.24.0 defect; decide each row under ADR-1611.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

The review of 2026-12-23T0615, run against `23b14fca0e` (`v0.4.0-preview.30`), found them again. Its newer wording, verbatim, wins where the two differ:

### Newer wording: STD-497 [Low] (NOT FIXED): TLS record and alert error texts differ

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed. Error text. Linux.**
- **Set-up:** a TCP proxy in front of a TLS server that corrupts or injects records.
- **Repro:** `curl -q -sS -k https://localhost:P/`, with and without `--trace-ascii /dev/null`

| Injected | Port | References |
|---|---|---|
| Random or over-long record | `0A000139 record layer failure`; with `-v`, `Failure when receiving data from the peer` | `0A000119 decryption failed or bad record mac`; `0A000096 encrypted length too long` |
| Oversized plaintext, `-v` | `tlsv1 alert record overflow` | `0A000092 data length too long` |
| Early EOF | `unexpected message` | `unexpected eof while reading` |
| Malformed alert | `length mismatch` | `invalid alert` |
| Unknown alert | `ssl/tls alert handshake failure` | `unknown alert type` |
| Many warning alerts | `tlsv1 alert user cancelled` | `too many warn alerts` |
| Server limited to TLS 1.0/1.1, `--tls-max 1.2` | `0A000410 handshake failure` | `0A000102 unsupported protocol` |

- **Source:** OpenSSL error mapping of both routes; BL-7040.
- **Acceptance:** texts equal the right column.

### Newer wording: STD-551 [Low] (NOT FIXED): Different exit or verify codes for some bad chains

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed. Certificate verification. Linux.**
- **Repro:** `curl -q -sS --cacert root.pem [--crlfile crl.pem] -w '%{exitcode} %{ssl_verify_result}' https://localhost:P/`

| Case | Port | References |
|---|---|---|
| Damaged leaf signature | exit 60, result 7 | exit 35 |
| Name constraint broken, plus CRL | result 47 | result 3 |
| Expired intermediate, plus CRL | result 10 | result 3 |
| Path length exceeded, partial chain | result 20 | result 25 |
| Origin refused through an HTTPS-proxy tunnel (`--proxy-cacert root.pem -x https://localhost:PP`, no `--cacert`) | exit 60, result 20 | exit 35, `error:00000000:lib(0)` |

- In the last row the port's answer is the more useful one.
- **Source:** the certificate verifier's check order; BL-7040.
- **Acceptance:** values equal the references, or the last row is recorded as deliberate.

## Acceptance criteria

- [x] STD-497's acceptance check holds on the platforms it names.
- [x] STD-551's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

2026-12-23, session lane 1. Partly done (`fix(tls): BL-7040 ...`): STD-497 cases (a), (b), (c) and (e) under `-v`.
STD-497's other cases and all of STD-551 are not done.

Measured with curl 8.24.0 (`curlimages/curl:8.24.0`, OpenSSL 3.5.10) and this build in
`mcr.microsoft.com/dotnet/runtime:10.0`, both against a raw TLS mock on the host, reached with
`--connect-to localhost:P:host.docker.internal:P`:

- Without `-v`, (a) (b) (c) (e) (g) (h) (i) (j) and a missing close_notify all matched already. Only `-v`, which takes the
  hand-built client, differed.
- Fixed: (a) and (b) now trace the sent alert and word `SSL_read`'s error; (c) `data length too long`; (e)
  `error:00000000:lib(0)::reason(0)`.
- (g), an empty handshake record `16 03 03 00 00`: curl sends `decode error (562)` and says
  `0A000126 ... unexpected eof while reading`; Curl sends `unexpected message` and says `0A0000F4 unexpected message`.
- (h), alert record `15 03 03 00 01 02`: curl sends `unexpected message (522)`, `0A0000CD ... invalid alert`; Curl traces
  a `Truncated message (0)` read and says `0A00009F length mismatch`.
- (i), `15 03 03 00 02 05 28`: curl traces the received `handshake failure`, sends `illegal parameter (559)` and says
  `0A0000F6 ... unknown alert type`; Curl says `ssl/tls alert handshake failure`.
- (j), six `15 03 03 00 02 01 5A`: curl traces five, sends `unexpected message (522)` and says
  `0A000199 ... too many warn alerts`; Curl fails at the first with `tlsv1 alert user cancelled`.
- Missing close_notify: curl traces `(OUT), TLS alert, decode error (562)` and
  `* OpenSSL SSL_read: ... 0A000126 ... unexpected eof while reading` before the closing line; Curl traces neither.
- (e) curl also writes `* OpenSSL SSL_connect: SSL_ERROR_ZERO_RETURN in connection to localhost:P `; Curl's run showed none.

Next step: (g) to (j) need the record parsing in `Curl.Tls` (`TlsAlertRecord`, `Tls13ClientConnection`,
`HandshakeMessageReader`) to count warning alerts and to carry OpenSSL's reason for a record it refuses, without moving
the Schannel build's texts, which use the same client. The missing close_notify lines belong in
`HandBuiltTlsConnection.ThrowWhenEndedWithoutCloseNotify`. STD-551 was not measured or read.

2026-12-27, session lane 6. Done in `e17f0ba9b9`, `5be9522c99`, `644bd3aa25` and `fe519e309c`, ADR-1997. Measured again first, against loopback servers, with
`curlimages/curl:8.24.0` (OpenSSL 3.5.10), `i81b4u/byo-curl:8.24.0-2026121601` and Curl on Linux; about 100 cases, each with
and without `-v`.

- STD-497. Already matched: (a), (b), (c), (e) and the TLS 1.0/1.1 server. Fixed: (g) to (j), a server that closes during the
  handshake, a missing `close_notify` and the `SSL_ERROR_ZERO_RETURN` line. Cause: the hand-built client ended at the first
  warning alert or empty record; it now applies OpenSSL's rules (`OpenSslHandshakeRecordRules`).
- STD-551. Already matched: the damaged leaf signature. Fixed: every row with a `--crlfile`, and the partial chain. Cause: the
  revocation lists were read after the signature, dates and names, where OpenSSL reads them before.
- Found on the way: Curl accepted a `--cacert` intermediate that is out of date. It is refused now, exit 60, result 10.
- The HTTPS-proxy row is a curl defect, in `Known-Upstream-Curl-Defects.md` since BL-7274. A second one is recorded there: a
  warning ahead of a TLS 1.3 ServerHello makes curl end a complete response with exit 56.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d5ef40a4 c777b69e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Backlog. Partly done: STD-497 (g) to (j), the close_notify lines and STD-551 remain; see Notes.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d5ef40a4 c777b69e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52143921972 passed
