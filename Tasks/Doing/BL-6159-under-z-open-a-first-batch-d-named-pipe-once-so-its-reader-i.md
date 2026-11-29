---
id: BL-6159
title: Under -Z open a first-batch -D named pipe once, so its reader is not ended at set-up
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/RunningTransferState.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelHeaderFileFailureTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6159 — Under -Z open a first-batch -D named pipe once, so its reader is not ended at set-up

## Goal

Under `-Z`, a first-batch `-D` naming a named pipe sends the header lines to its reader, as with curl, which opens
the file once.

## Context

Left by BL-6145 (2026-11-29): `HeaderFileSetupFailureAsync` opens a first-batch `-D` file and closes it, and the
transfer opens it again when it starts. For a FIFO off Windows the reader sees end of file at the close, and the
second open then waits for a reader (reasoned from the code, not measured: lanes run on Windows). Keeping the
set-up stream is not enough by itself: two transfers appending to one file would each hold the position it had at
set-up. The `-T` probe (`UploadFileOpensAsync`) opens twice too; check it for a FIFO.

## Acceptance criteria

- [ ] A unit test in `Curl.Console.UnitTests` shows a first-batch `-D` file that is not a regular file opened once.
- [ ] Two first-batch transfers sharing one regular `-D` file still write both heads, as pinned by a unit test.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c75f99d3 914fab35 3d836d5e.
