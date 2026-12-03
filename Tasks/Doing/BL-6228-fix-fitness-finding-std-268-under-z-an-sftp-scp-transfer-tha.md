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
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/ParallelRunFailedInitEndsRunTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 65bb1a35 056c5aa6 06ae493a efc6e1b7.
