---
id: BL-6171
title: Open the -D file of an option group that gets a transfer with no URL after a skipped --etag-save glob
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6162]
touches: [Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagSkippedTransferTests.cs, Documentation/Planning/Decisions/ADR-1509-the-group-after-a-skipped-etag-save-transfer-transfers-the-skipped-url.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6171 — Open the -D file of an option group that gets a transfer with no URL after a skipped --etag-save glob

## Goal

A `-D` file of an option group that gets a transfer with no URL is opened as curl 8.22.0 opens it.

## Context

BL-6162 added those transfers (`CurlCommandRunner.NoUrlTransfers.cs`, ADR-1509). curl's
`create_single` (`src/tool_operate.c`) calls `setup_headerfile` before `select_next_url` finds no
URL, so the file is created, or truncated or appended to; measured 2026-11-29:
`--etag-save nodir/x 'U/{a,a2}' --next U/b --next -D hdr.txt U/d` leaves `hdr.txt`.

## Acceptance criteria

- [x] The command above leaves the same `hdr.txt` bytes as curl 8.22.0, measured with an existing file too.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] ADR-1509's "Not copied yet" section states what is true afterwards.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Added ADR-1509 to `touches`: an acceptance criterion changes it. No task in Doing named it.
- Measured curl 8.22.0 (Windows) directly with `file:` URLs, which write header lines to `-D` without a
  server. The task's command leaves `hdr.txt` empty, new or existing (truncated). The group that took the
  skipped URL appends; later groups truncate; a group skipped for `--etag-save` leaves its file alone.
- Also measured and copied: a `-D` file that cannot be opened (or directory made) prints its line, stops the
  setup, fails every transfer set up with exit 23 and `%{xfer_id}` -1, and adds no `--libcurl` perform.
- Ten command lines compared between real curl and the built Curl: identical but for `Last-Modified` times.
- `ParallelFirstBatch.cs` (held by BL-6159) is left alone: the no-URL path calls `OpenHeaderFileAsync` itself.
- Pipeline `direct`; ADR-1509 amended rather than a new ADR (Decided by Claude under Stewart's delegation).
- Quality (`Measure-CodeQuality.ps1 -Library Curl.Console`, once): 100% line and branch; `EndGroupUrlsAsync` read complexity 12,
  so its reporting loop moved into `TransferGroupsWithNoUrlAsync`; build and Curl.Console fast tests green after that.
- Fast tests, whole solution: 59659 passed, 366 skipped, none failed.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 89b318da 6062d7e5 584a4d46 3d836d5e.
- 2026-11-29: Doing -> Done. The -D file of a group with a transfer with no URL is opened as curl 8.22.0 opens it, including the exit 23 when it cannot be.
