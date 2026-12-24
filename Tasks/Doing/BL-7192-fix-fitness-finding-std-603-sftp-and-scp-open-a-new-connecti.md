---
id: BL-7192
title: Fix fitness finding STD-603: SFTP and SCP open a new connection and log in again after a failed transfer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7192 — Fix fitness finding STD-603: SFTP and SCP open a new connection and log in again after a failed transfer

## Goal

Finding STD-603 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-603 [Low] (new): SFTP and SCP open a new connection and log in again after a failed transfer

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Area:** SFTP and SCP reuse. **Platform:** Both.
- **Set-up:** `linuxserver/openssh-server:10.3_p1-r2-ls244` on port P, user `test:test`.
- **Repro:** `curl -s -k -u test:test sftp://HOST:P/config/no1 sftp://HOST:P/config/sshd.pid -w "[%{exitcode}|%{num_connects}]"`
- **Expected:** `[78|1]`, then the file and `[0|0]`.
- **Actual:** `[78|1]`, then the file and `[0|1]`. The same happens with SCP, a missing folder, a failed upload and `-C` past the end.
- **Likely source:** the failure paths of the SFTP and SCP handlers (exact class not found).
- **Acceptance check:** the repro prints `[0|0]` for the second URL.

## Acceptance criteria

- [ ] STD-603's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: e8a1db36 be179a8f 06ae493a c271975f efc6e1b7.
