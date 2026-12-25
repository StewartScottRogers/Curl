---
id: BL-7320
title: End a -Z run with exit 2 when an extension option value is refused
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7320 — End a -Z run with exit 2 when an extension option value is refused

## Goal

A `-Z` run whose extension options are refused ends with exit 2, as the same run without `-Z` does.

## Context

Found in BL-7254. Measured on 2026-12-24 on Windows with the built curl and a `--wireguard` file whose `PrivateKey` is not 32 bytes of base64: `curl --wireguard bad.conf <url> <url>` ends with exit 2, and the same command with `-Z` writes the same two error lines but ends with exit 0. A script takes the refused run for a success.

Only read, not proven: `CurlCommandRunner.TransferAllAsync` returns `FailedInit` for an `ExtensionOptionConflictException`, but `EndParallelRunAsync` returns `run.ExitCode`, which knows only the transfers' results, and none was started. Two extension options that claim one connection throw the same exception, so they should end the same way. Other run-ending codes that no transfer reports, such as a malformed URL glob under `-Z`, take the same path: check them against curl before changing what they return.

## Acceptance criteria

- [x] A `-Z` run with a refused extension option value ends with exit 2 and the same error lines as without `-Z`, pinned by a unit test in `Curl.Console.UnitTests`.
- [x] A `-Z` run with two extension options that claim one connection ends with exit 2, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: the refused group starts no transfer, so the -Z run's exit code never heard of it. Fixed by recording it as the run's setup failure; earlier groups' transfers still run (ADR-1929).
- Tests: ExtensionConnectionHookTests. Curl.Console.UnitTests 4008 passed, Conformance 4713, Conformance.Extended 1751, Extension.Composition 99; Curl.Console 100/100, 0 failing members.
- Commit: the fix(console) BL-7320 commit. A malformed glob under -Z was already recorded and is unchanged.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 387f89af 8f8df237 c271975f.
- 2026-12-24: Doing -> Done. CI run 51616771716 passed
