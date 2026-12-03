---
id: BL-6235
title: Fix fitness finding STD-275: under -Z, a -D file shared across --next groups keeps only the last group's headers
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/RunningTransferState.cs, Curl.Console.UnitTests/ParallelDumpHeaderAcrossNextGroupsTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6235 — Fix fitness finding STD-275: under -Z, a -D file shared across --next groups keeps only the last group's headers

## Goal

STD-275 from the outside fitness review of 2026-12-02T1448 no longer reproduces: under -Z, a -D file shared across --next groups keeps only the last group's headers. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (data loss: earlier header dumps are overwritten) · **Confidence:** Confirmed (4 runs, 2 variants) · **Area:** `-D` with `-Z` and `--next`, Windows build. Next to the BL-6174 / ADR-1520 fix.
- **Server:** any HTTP/1.1 server; e.g. `mccutchen/go-httpbin:2.26.0` on `127.0.0.1:P` (`/status/201`, `/status/202`, `/status/203`).
- **Repro:** `curl -sS -Z -D h.txt -o NUL http://127.0.0.1:P/status/201 --next -D h.txt -o NUL http://127.0.0.1:P/status/202 --next -D h.txt -o NUL http://127.0.0.1:P/status/203; grep HTTP h.txt` (also with `--parallel-max 1`).
- **Expected (REF1 8.22):** `h.txt` holds three status lines (`HTTP/1.1 201`, `202`, `203`), 120 bytes. (Without `-Z`, both curls keep only the last head; the port matches there.)
- **Actual (.NET Windows):** `h.txt` holds only `HTTP/1.1 203 …` (38 bytes); the 201 and 202 heads are lost. Within one group (`-D h.txt` for each URL) the port matches curl.
- **Likely location:** `Curl.Console`, where `-D` is opened per transfer under `-Z`: the first transfer of each later `--next` group still opens the file with truncation, while curl's later groups append.
- **Acceptance check:** under `-Z`, `grep -c HTTP h.txt` prints `3`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] under `-Z`, `grep -c HTTP h.txt` prints `3`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/ParallelDumpHeaderAcrossNextGroupsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured with curl 8.23.0 (Git for Windows) through Record-CurlExchange.ps1, three --next groups, each -D h.txt: -Z gives all three heads (126 bytes), without -Z only the last (39). Two groups with different -D names under -Z: both files are truncated (pre-existing content gone), so the append is per name, not per group: only the first open of a name in the -Z first batch truncates, later opens of that name append.
Cause: the first batch opened the file at set-up, but each transfer then reopened it, truncating again for its group's first transfer. Fix: set-up truncates only for the first open of a name (RunningTransferState.HeaderFileOpenedAtSetUp, headerFilesOpenedAtSetUp), and the transfer's own open then appends. Built Curl.Console now gives 126 bytes / 201,202,203 under -Z.
Not fixed: with --parallel-max 1, curl 8.23.0 (and 8.22.0 here) keeps the last M+1 heads (202,203 of three; 205,206 of six; with --parallel-max 2, the last three), not all, contrary to the finding; Curl keeps only the last. That depends on when curl sets up transfers beyond the first batch; the finding's acceptance check (default -Z) is met. --ai-help does not describe -D truncation, so it is unchanged.
Tests: Curl.Console.UnitTests 3589 passed, 41 skipped, 0 failed (5 new in ParallelDumpHeaderAcrossNextGroupsTests); whole solution builds with 0 warnings.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 282c6c4f 6d537ceb 06ae493a 1e5edaba efc6e1b7.
- 2026-12-02: Doing -> Done. Default -Z shared -D file keeps every group's headers; verified against curl 8.23.0
