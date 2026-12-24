---
id: BL-7287
title: Report a plugin helper's error when it ends before reading the capabilities line
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7287 — Report a plugin helper's error when it ends before reading the capabilities line

## Goal

A `curl-proto-*` helper that answers `error denied` and ends without reading any input gives that error on Linux and macOS, as it does on Windows.

## Context

The helper part of fitness finding EXT-263 (review of 2026-12-23T0615), still reproducing when BL-7211 re-checked it; BL-7061 fixed the case where the pipe breaks after the capabilities line is written. Measured 2026-12-23: a helper `curl-proto-xq` that is `printf "put\nget\n\nerror denied\n"` and nothing else, `curl -q -sS -T f xq://h/p` (f of 10 bytes or 3 MB): the Linux build exits 56 with `Failure talking to curl-proto-xq: Broken pipe`, four runs of four; the Windows build (a `.cmd` helper) prints `curl-proto-xq.cmd: denied`. With `read x` first in the Linux helper it prints `curl-proto-xq: denied`. So, as read in `HelperExchange.RunAsync`, the unguarded `WriteLineAsync("capabilities")` is what fails.

## Acceptance criteria

- [x] With a helper that reads nothing, the run reports `curl-proto-xq: denied` and exit 56 on every platform.
- [x] A focused platform-neutral unit test with a helper process whose input is broken from the start pins it.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Done in the `fix(plugin): BL-7287` commit. Cause: a broken pipe on the `capabilities` line ended the run before the
helper's reply was read. Pinned by `HelperBrokenInputTests` (2 cases failed before). Linux (WSL Ubuntu, self-contained
non-AOT build): `error denied` helper, `-T` of 10 bytes and 3 MB, twice each: `curl: (56) curl-proto-xq: denied`. A helper
that says nothing and exits 0 with a broken pipe is now exit 8, `closed its output before ending its capabilities`, as
when the pipe holds; `Execute_BrokenPipe_FailsWithExit56`'s stand-in now sends its capabilities so it still pins exit 56.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 7156a6aa c94f72a6 aa16e487.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
