---
id: BL-6228
title: Fix fitness finding STD-268: under -Z, an SFTP/SCP transfer that fails with exit 2 (no known_hosts file) does not end the run as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/ParallelRunFailedInitEndsRunTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6228 — Fix fitness finding STD-268: under -Z, an SFTP/SCP transfer that fails with exit 2 (no known_hosts file) does not end the run as curl does

## Goal

STD-268 from the outside fitness review of 2026-12-02T1448 no longer reproduces: under -Z, an SFTP/SCP transfer that fails with exit 2 (no known_hosts file) does not end the run as curl does. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows, 2 runs) · **Area:** SFTP/SCP with `-Z`, Windows build.
- **Server:** `atmoz/sftp:alpine` on `127.0.0.1:45222` (user `test:test`, file `upload/ep.txt`). The user profile has no `.ssh/known_hosts`, and `-k` is not given.
- **Repro:**
  - `curl -sS -w "[%{exitcode}]\n" -Z -o o1 -o o2 sftp://test:test@127.0.0.1:45222/upload/ep.txt scp://test:test@127.0.0.1:45222/upload/ep.txt; echo rc=$?`
  - the same with `-Z --parallel-max 1`
- **Expected (REF1 8.22):** in both modes one `curl: Could not find a known_hosts file`, one `curl: (2) Failed initialization`, one `[2]`, `rc=2` (the same as sequential mode).
- **Actual (.NET Windows):** `-Z`: both error lines twice and `[2]` twice, `rc=2`. `-Z --parallel-max 1`: `[2]`, then `curl: (42) Transfer aborted due to critical error in another transfer` and `[42]`. Sequential mode matches.
- **Likely location:** the parallel runner in `Curl.Console/CurlCommandRunner.cs` (fail-early / abort handling): curl treats exit 2 (`CURLE_FAILED_INIT`) as ending the whole run without reporting the queued transfers.
- **Acceptance check:** both repros print one error pair and one `[2]`, and exit 2.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] both repros print one error pair and one `[2]`, and exit 2.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/ParallelRunFailedInitEndsRunTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Re-measured 2026-12-03 on the reference curl 8.23.0 (Git for Windows PortableGit 2.56.1.2, libssh2 1.11.1), HOME with no `.ssh/known_hosts`, a WSL OpenSSH sshd on 127.0.0.1:2222 (rsa host key, DH group14/ecdh-nistp256 so libssh2 can exchange keys) and a refused port 127.0.0.1:1.
- The premise is gone (BL-6267, ADR-1536): a missing known_hosts file no longer exits 2. Reference: refused port -> exit 7; reachable server -> it connects and the host-key check fails with `curl: (60) SSL peer certificate or SSH remote key was not OK`, `[60]`.
- `-Z` and `-Z --parallel-max 1` with `sftp://` + `scp://` on the reachable server: reference prints two exit-60 errors and `[60]` twice, rc=60, no 42. Mixed with a refused-port scp and a failing file URL, every transfer reports its own code (60, 7, 37); exit 60 ends nothing. Built Curl.Console gives the same transfers/codes (only the ordering of stdout against stderr lines differs, an artifact of piping both; the run's exit is the last-finishing transfer's, in both).
- Exit 2 under -Z still ends the run in the reference (a libssh2 key-exchange failure `curl: (2) Failure establishing ssh session`): beside it, the queued transfer reports `[42]` (`-Z`) or `curl: (2) Failed initialization` `[2]` (`--parallel-max 1`), rc=2. Curl already has this run-ending rule for FailedInit (`CurlCommandRunner.RunEndingFailures.cs`); no product change needed.
- Added `Curl.Console.UnitTests/ParallelRunFailedInitEndsRunTests.cs` pinning exit 60 for sftp+scp under -Z (parallel-max 1 and 2) ending nothing, a sibling still completing, and FailedInit from sftp aborting scp with 42 / exit 2. No product code changed, so no quality measurement was needed. Criterion 1 is left unticked: its exit-2 / one-error-pair expectation no longer describes 8.23.0.
## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 65bb1a35 056c5aa6 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Deferred. Decided by Claude under Stewart's delegation: curl 8.23.0 no longer fails with exit 2 for a missing known_hosts (BL-6267, ADR-1536); it connects first and the host-key check fails with exit 60, which ends no -Z run, and Curl matches; a pinning test was added
