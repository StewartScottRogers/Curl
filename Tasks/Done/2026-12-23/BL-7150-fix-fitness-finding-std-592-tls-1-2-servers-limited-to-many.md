---
id: BL-7150
title: Fix fitness finding STD-592: TLS 1.2 servers limited to many common suites fail unless `-v` is given
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7150 — Fix fitness finding STD-592: TLS 1.2 servers limited to many common suites fail unless `-v` is given

## Goal

Finding STD-592 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-592 [High] (new): TLS 1.2 servers limited to many common suites fail unless `-v` is given

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **High, Confirmed. TLS 1.2 ciphers. Linux; Windows is fine (65 of 65).**
- **Set-up:** nginx `ssl_protocols TLSv1.2; ssl_ciphers ECDHE-RSA-CHACHA20-POLY1305:@SECLEVEL=0;`. GnuTLS 3.8.12 servers limited to RSA key exchange, DHE-RSA or AES-128-CBC also fail.
- **Repro:** `curl -q -sS -m 8 --cacert root.pem https://localhost:P/`
- **Expected:** 200, exit 0 (`ci`, `byo`).
- **Actual:** exit 35, `error:0A000410 ... handshake failure`. The same command with `-v` gives 200.
- **Failing suites:**
  - ECDHE-RSA-CHACHA20-POLY1305, ECDHE-RSA-AES128/256-SHA, ECDHE-ECDSA-AES128-SHA
  - AES128/256-GCM, AES128/256-SHA256 and AES128/256-SHA with RSA key exchange, except AES256-SHA384
  - every DHE-RSA suite tried
- **Source:** `SslStreamTlsProvider.cs`. Probable cause: no `CipherSuitesPolicy` is set without `--ciphers`, so .NET's short default list applies. Passing `--ciphers` explicitly works.
- **Acceptance:** 200 for each suite above without `-v`.
- **Second check by the orchestrator:** reproduced twice each on Linux for ECDHE-RSA-CHACHA20-POLY1305 and AES128-GCM-SHA256; both work with `-v`.

## Acceptance criteria

- [x] STD-592's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: without a `CipherSuitesPolicy`, .NET on Linux offers its own short suite list. `SslStreamTlsProvider` now offers OpenSSL's default suites there when no cipher option is given (ADR-1802, amends ADR-0011). macOS keeps the platform's list, unmeasured; Windows is unchanged.

Run on Linux with the built curl, without `-v`, against `openssl s_server` on loopback limited to one TLS 1.2 suite: the preview build failed with exit 35 on 17 of the 19 suites tried (all but ECDHE-RSA-AES128-SHA256 and ECDHE-RSA-AES256-GCM-SHA384), the fixed one gave 200 for all 19: the ECDHE-RSA suites with CHACHA20-POLY1305, AES128-SHA, AES256-SHA, AES128-SHA256 and AES256-GCM-SHA384; ECDHE-ECDSA-AES128-SHA; AES128/256-GCM, -SHA256 and -SHA with RSA key exchange; and DHE-RSA with AES128/256-GCM, CHACHA20-POLY1305, AES128/256-SHA and AES128/256-SHA256. The finding's nginx and GnuTLS servers were not rebuilt.

Two transfers in one run make two full handshakes to `openssl s_server`, before this change and after it; curl resumes the second. The unit test that negotiates single suites runs only on Linux, so CI is its first run.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 479d65cb be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51389200858 passed
