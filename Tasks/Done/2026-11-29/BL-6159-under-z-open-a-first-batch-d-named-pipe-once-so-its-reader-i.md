---
id: BL-6159
title: Under -Z open a first-batch -D named pipe once, so its reader is not ended at set-up
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.ParallelRunSetup.cs, Curl.Console/RunningTransferState.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelHeaderFileFailureTests.cs, Curl.Console.UnitTests/InMemoryFileSystem.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] A unit test in `Curl.Console.UnitTests` shows a first-batch `-D` file that is not a regular file opened once.
- [x] Two first-batch transfers sharing one regular `-D` file still write both heads, as pinned by a unit test.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- At set-up a first-batch `-D` stream is closed when it can be sought (a regular file: the transfer reopens it and
  appends after earlier transfers) and kept on `RunningTransferState` when it cannot (a named pipe: curl opens it
  once per transfer, so a close would end the reader). `Stream.CanSeek` is the test rather than a `stat` call: it
  is the property that matters (a stream with no position cannot be overwritten), needs no platform branch and a
  fake file system can give it. A kept stream no transfer takes is closed when the run ends.
- Added to `touches` (no other task in Doing named them): `CurlCommandRunner.ParallelRunSetup.cs` (the close at
  the run's end), `InMemoryFileSystem.cs` (unseekable and append-to-written fakes), `Curl.Console/CLAUDE.md`.
- `-T` checked: the probe has the same double open for a FIFO (reasoned, not measured). Filed as BL-6173.
- Found beside it: two `-Z` transfers holding one regular `-D` file open at once overwrite each other, because
  .NET's `FileMode.Append` keeps each stream's own position. Filed as BL-6174.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Console`: 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c75f99d3 914fab35 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z a first-batch -D named pipe is opened once and kept for its transfer; regular files are still reopened
