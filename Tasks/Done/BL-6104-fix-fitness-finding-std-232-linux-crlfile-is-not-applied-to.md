---
id: BL-6104
title: Fix fitness finding STD-232: Linux: --crlfile is not applied to an HTTPS proxy when --proxy-crlfile is absent, so a revoked proxy certificate is accepted
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/EasyOptionsFromCommandLine.cs, Curl.Console.UnitTests/EasyOptionsFromCommandLineTests.Tls.cs, Curl.Engine.UnitTests/TlsClientOptionsMappingTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6104 — Fix fitness finding STD-232: Linux: --crlfile is not applied to an HTTPS proxy when --proxy-crlfile is absent, so a revoked proxy certificate is accepted

## Goal

STD-232 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: Linux: --crlfile is not applied to an HTTPS proxy when --proxy-crlfile is absent, so a revoked proxy certificate is accepted. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared setup: A self-signed `root.pem` signs `int1.pem`, which signs `leaf1` (SAN `localhost`, `127.0.0.1`). TLS servers in WSL send leaf1 + int1 and answer `hello`: port 22101 as an origin and 22121 used as an HTTPS proxy. CRL files: `allcrl.pem` (an int1 CRL revoking leaf1 plus an empty root CRL), `allcrl_empty.pem` (empty root and int1 CRLs), `int1_empty.crl`, `root.crl.pem`, and `rootrevint.crl.pem` (a root CRL revoking int1). The reviewer's scripts are `start.sh`, `lib.sh`, `r6.sh`, `r7.sh` and `n6/gen.sh`. All commands run in WSL with the Linux build; the reference is REF2 (OpenSSL curl 8.18).

The finding, verbatim:

- **Severity:** High (revocation bypass on the proxy connection) · **Confidence:** Confirmed (2 runs, 4 forms; re-verified by the orchestrator) · **Area:** HTTPS-proxy TLS, CRL, Linux build. Next to the STD-219 fix.
- **Repro (WSL):**
  - `curl -sS --proxy-cacert root.pem --crlfile allcrl.pem -x https://localhost:22121 http://example.invalid/`
  - the same with `--proxy-capath <directory holding the hashed root.pem>` instead of `--proxy-cacert`
  - `curl -sS --proxy-cacert root.pem --crlfile int1_empty.crl -x https://localhost:22121 http://example.invalid/`
- **Expected (REF2 8.18):** `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)`, exit 60; with `int1_empty.crl`, `unable to get certificate CRL (3)`, exit 60. The curl tool sets `CURLOPT_PROXY_CRLFILE` from `--crlfile` when `--proxy-crlfile` is not given.
- **Actual (.NET Linux):** `hello`, exit 0, empty stderr. With `--proxy-crlfile` given explicitly the port matches REF2. (On Windows, Schannel REF reports "revocation status is unknown" for these cases and the Windows port matches.)
- **Likely location:** `Curl.Console/EasyOptionsFromCommandLine.cs`, `ProxyTlsOf`: `RevocationListFile = options.ProxyCertificateRevocationListFile` needs `?? options.CertificateRevocationListFile`, as `CertificateAuthorityPath` already falls back. The `--libcurl` output may need the same change.
- **Acceptance check:** the first repro prints `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)` and exits 60.

## Acceptance criteria

- [x] the first repro prints `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)` and exits 60.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Fix: `ProxyTlsOf` takes `--crlfile` when `--proxy-crlfile` is not given, as curl's tool does.
- Added to `touches`: the two test files. `TlsClientOptionsMappingTests` pinned that `--crlfile`
  never reached the proxy, which was the defect. No other task in Doing on
  `origin/work/dark-factory` named either file (checked 2026-11-28).
- Verified end to end in WSL on 2026-11-28 with a revoked leaf behind `openssl s_server` as the
  HTTPS proxy: curl 8.18.0 and a self-contained linux-x64 publish of this change both print the
  expected `curl: (60)` text and exit 60.
- Windows is unchanged: `ServerCertificateVerification` reads no CRL list in the Schannel build.
- `--libcurl`: curl 8.18.0 writes `CURLOPT_CRLFILE` and `CURLOPT_PROXY_CRLFILE`; the port writes
  neither. That is a separate gap in `Curl.Cli.UnitLibrary`, filed as BL-6121.
- No ADR: this follows curl, with no design choice to record.
- `Measure-CodeQuality.ps1 -Library Curl.Console`: 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 1940f249 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. --crlfile now reaches an HTTPS proxy without --proxy-crlfile; revoked proxy certificate exits 60 on Linux
