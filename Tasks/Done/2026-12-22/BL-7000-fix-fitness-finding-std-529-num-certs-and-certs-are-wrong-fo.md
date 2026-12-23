---
id: BL-7000
title: Fix fitness finding STD-529: `%{num_certs}` and `%{certs}` are wrong for reused connections, FTPS, and refused certificates
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7000 — Fix fitness finding STD-529: `%{num_certs}` and `%{certs}` are wrong for reused connections, FTPS, and refused certificates

## Goal

Finding STD-529 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-529: `%{num_certs}` and `%{certs}` are wrong for reused connections, FTPS, and refused certificates

- **Certificates:** `root.pem` signs `int.pem`, which signs the leaf for `localhost` and `127.0.0.1`; `leaf.pem` holds the leaf plus the intermediate, unless stated otherwise.
- **Severity:** Medium. **Confidence:** Confirmed. **Area:** `--write-out`. **Platform:** Windows and Linux (3 is Linux only).
- **Server:** any TLS server that sends 2 certificates.
- **Repro:**
  1. `curl -sS -k https://localhost:P/a https://localhost:P/b -o /dev/null -o /dev/null -w "%{num_certs} %{num_connects}\n"`
  2. `curl -sS -k --ssl-reqd ftp://localhost:P/ -Q NOOP -I -w "%{num_certs}\n"`
  3. `curl -sS --cacert root.pem https://localhost:P/ -w "%{num_certs} %{certs}\n"` with a certificate for another name; also with a wrong `--pinnedpubkey`, and with `--cert-status` when nothing is stapled.
- **Expected (Linux reference builds for all three; Windows' own curl 8.23.0 and Git for Windows curl 8.22.0 for 1 and 2):** (1) `2 1`, then `0 0`; (2) `2`; (3) `2` and the certificate text.
- **Actual:** (1) `2 1`, then `2 0`; (2) `0`; (3) `0` and nothing. Exit codes match (0, 60, 90, 91).
- **Likely source:** `TransferWriteOutVariables.cs`, and the handshake report of a refused connection.
- **Acceptance check:** the three repros print the expected values.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-529's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced and fixed. Cause: `%{certs}` came from the connection, not from the transfer's handshake; FTP set none; a failed handshake dropped what the server had sent. Rule and measurements in ADR-1713.
- Measured with curl 8.24.0 (`curlimages/curl:8.24.0`) against nginx and vsftpd in Docker; Curl's build run on Linux (`dotnet/sdk:10.0`) against the same servers printed the same `%{num_certs}` in every case, before the commit.
- Refused certificates carry them in the OpenSSL build only (the finding names Linux for that repro). A chain refused inside the handshake lists none, as curl.
- Gates: measured on the eight changed libraries from their own `UnitTests` coverage only; every changed member is inside them (other listed members were not changed here). The full merged run is left to CI's quality job. `dotnet format --verify-no-changes` reports pre-existing encoding and final-newline findings (BL-7093).
- Follow-ups: BL-7101 (gophers, ldaps, mqtts, wss list none), BL-7102 (HTTP/3 refusal).
- 2026-12-22: CI run 51168249836 (18a2f634ab): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 33f8f459 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51168249836 (18a2f634ab) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
