---
id: BL-6975
title: Fix fitness finding STD-519: Linux: certificates with 1024-bit keys or SHA-1 signatures are accepted; curl refuses them with exit 60
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6975 — Fix fitness finding STD-519: Linux: certificates with 1024-bit keys or SHA-1 signatures are accepted; curl refuses them with exit 60

## Goal

Finding STD-519 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-519: Linux: certificates with 1024-bit keys or SHA-1 signatures are accepted; curl refuses them with exit 60

- **Certificates:** `root.pem` signs `int.pem`, which signs the leaf for `localhost` and `127.0.0.1`; `leaf.pem` holds the leaf plus the intermediate, unless stated otherwise.
- **Severity:** High (security weakening). **Confidence:** Confirmed (two runs, both reference builds). **Area:** certificate verification. **Platform:** Linux.
- **Server:** `openssl s_server -www -cipher ALL:@SECLEVEL=0` with a chain that otherwise verifies against `root.pem`: (a) a 1024-bit RSA leaf, (b) a leaf from a 1024-bit CA, (c) a leaf or an intermediate signed with SHA-1.
- **Repro:** `curl -sS --cacert root.pem https://localhost:P/`. Also for an HTTPS proxy with `--proxy-cacert root.pem`, and against a normal 2048-bit leaf with `--ciphers DEFAULT@SECLEVEL=3`.
- **Expected (Linux reference builds):** exit 60 and `%{ssl_verify_result}` 66, 67 or 68:
  - (a) `SSL certificate problem: EE certificate key too weak`
  - (b) `… CA certificate key too weak`
  - (c) `… CA signature digest algorithm too weak`
  - `DEFAULT@SECLEVEL=3` with the 2048-bit leaf gives (a).
- **Actual:** exit 0, HTTP 200, verify result 0, with no warning. With `-k` against (a) the verify result is 20 instead of 66. SHA-1 is still accepted under `DEFAULT@SECLEVEL=1`, which curl refuses.
- **Likely source:** `ServerCertificateVerification*.cs` has no security-level check. `HandBuiltTlsProvider` reads `@SECLEVEL` only for protocol versions. I found no mention of this in the port's documentation.
- **Acceptance check:** (a) to (c) exit 60 with the texts and codes above, for servers and HTTPS proxies. `--ciphers DEFAULT@SECLEVEL=0` accepts them, as curl does.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-519's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: .NET's chain engine has no OpenSSL security level, and Curl had no check of its own. Decision and the
  measured table: ADR-1684.
- Fix: `ServerCertificateVerification.SecurityLevel.cs` holds the chain to `OpenSslSecurityLevel` through the ratings
  of `CertificateSecurityLevel`. Tests: `ServerCertificateVerificationTests.SecurityLevel.cs`,
  `CertificateSecurityLevelTests.cs` and one HTTP/3 case in `TcpConnectorQuicTests.VerifyResult.cs`. With the level
  forced to 0, 15 of them fail.
- Ran on Linux too: a linux-x64 (JIT) build in the .NET SDK image (OpenSSL 3.0.13) against 47 `openssl s_server`
  chains, beside `curlimages/curl:8.24.0`, by default, with `-k` and at `@SECLEVEL=` 0, 1, 3 and 4, and through
  HTTPS proxies. Exit codes, texts and verify results agree, except ML-DSA chains, which that image's OpenSSL
  cannot verify, and P-256 and Ed25519 leaves at level 4 (exit 60 for curl's 35: Curl still offers the signature
  algorithms OpenSSL drops there).
- macOS never ran: it takes the OpenSSL build's branch. HTTP/3 was measured on real curl; Curl's is covered by a unit test only.
- Quality: the full run over all 23 consumer test projects (30,468 tests passed) left two members outside a gate, both new here;
  they were then simplified and pass, measured from `Curl.Networking.UnitTests` alone.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: d0da1a8f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. The OpenSSL build refuses weak server and proxy certificate chains as curl does (e54abc48de, ADR-1684). CI run 51042655719 (68acf30af4; build, tests on all three systems and quality passed, two macOS side jobs were cancelled) passed build, tests (Windows, Linux, macOS) and quality.
