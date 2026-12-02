---
id: BL-6187
title: Under -Z --fail-early send no request when a later first-batch transfer fails at once with a URL error, and end no-URL -w lines in LF off Windows
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6182]
touches: [Curl.Console/ParallelRun.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-12-02
---
# BL-6187 — Under -Z --fail-early send no request when a later first-batch transfer fails at once with a URL error, and end no-URL -w lines in LF off Windows

## Goal

A first-batch transfer sends no request when a later transfer of the batch fails at once under `-Z --fail-early` with a URL error, and the `-w` lines of transfers with no URL end as curl's do off Windows.

## Context

Found by BL-6182 (ADR-1525). Only transfers with no URL are started first (`ParallelRun.InStartOrder`,
`NoteLastHeldFailsAtOnce`), so `-Z -sS --fail-early U/a 'http://[x'` may send `U/a`'s request; measure
curl 8.22.0 first. Also seen in the code, not measured:
`CurlCommandRunner.ReportTransferWithNoUrlAsync` passes `standardOutputSwitchedToBinary` to `WriteOutAsync`
without `!runsOnWindows`, so a run on Linux or macOS in which no transfer has switched standard output ends
those `-w` lines in CR LF.

## Acceptance criteria

- [x] `-Z -sS --fail-early U/a 'http://[x'` against a loopback server answering after 200 ms gives the same requests, stdout, stderr and exit code as curl 8.22.0.
- [x] A unit test pins that with `runsOnWindows: false` the `-w` line of a transfer with no URL ends in a bare line feed when every other transfer writes to a file.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

Measured the platform curl with a 200 ms loopback server: `-Z -sS --fail-early U/a http://127.0.0.1:99999/` sends no request, `1 3` then `0 42`, exit 3. `http://[x` is a glob error that never reaches the batch and already matched. Fix: ADR-1527 (a rejected URL is noted as failing at once) and `!runsOnWindows` for no-URL `-w` lines. Linux and macOS: tests are platform-neutral.

## Log

- 2026-11-29: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: dd6310d0 77cad2e3 3d836d5e.
- 2026-12-02: Doing -> Done. A rejected URL in a -Z --fail-early first batch starts first so no request is sent; no-URL -w lines end in LF off Windows (ADR-1527)
