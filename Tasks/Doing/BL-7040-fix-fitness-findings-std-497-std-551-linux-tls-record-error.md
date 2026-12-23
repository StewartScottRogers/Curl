---
id: BL-7040
title: Fix fitness findings STD-497, STD-551: Linux TLS record-error texts and certificate-failure codes differ from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.ChainErrors.cs]
requirement: none
created: 2026-12-21
completed:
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

- [ ] STD-497's acceptance check holds on the platforms it names.
- [ ] STD-551's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d5ef40a4 c777b69e be179a8f 06ae493a c271975f efc6e1b7.
