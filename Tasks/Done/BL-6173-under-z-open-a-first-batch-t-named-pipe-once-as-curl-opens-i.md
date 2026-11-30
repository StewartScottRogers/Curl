---
id: BL-6173
title: Under -Z open a first-batch -T named pipe once, as curl opens it
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CurlCommandRunner.UrlSetup.cs, Curl.Console/RunningTransferState.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelUploadPipeTests.cs, Curl.Console.UnitTests/InMemoryFileSystem.cs, Curl.Console/CurlCommandRunner.Upload.cs, Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs, Curl.Console/CurlCommandRunner.ParallelRunSetup.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6173 — Under -Z open a first-batch -T named pipe once, as curl opens it

## Goal

Under `-Z`, a first-batch `-T` naming a named pipe uploads what its writer sends, the pipe opened once, as curl
opens it.

## Context

Found in BL-6159 (2026-11-29), reasoned from the code, not measured (lanes run on Windows).
`UploadFileOpensAsync` (`CurlCommandRunner.ParallelFirstBatch.cs`) opens a first-batch `-T` file and closes it,
`UploadFileSizeAsync` (`CurlCommandRunner.ParallelSkippedTransfers.cs`) may open it again for the `--libcurl`
source, and the transfer opens it once more. For a FIFO off Windows the close breaks the writer's pipe and the
next open waits for a new writer. BL-6159 fixed the same for `-D` by keeping a stream that cannot be sought on
`RunningTransferState` and handing it to the transfer.

## Acceptance criteria

- [x] A unit test in `Curl.Console.UnitTests` shows a first-batch `-T` file that cannot be sought opened for reading once, its bytes given to the transfer.
- [x] A kept stream no transfer takes, as in an abandoned batch, is closed, as pinned by a unit test.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Added to `touches`: `CurlCommandRunner.Upload.cs` (the transfer takes the kept open), `AbandonedBatchLibcurl.cs`
  (hands the state to `UploadFileSizeAsync`), `ParallelRunSetup.cs` (closes what no transfer took) and
  `Curl.Console/CLAUDE.md`. No other task in Doing on `origin/work/dark-factory` named them.
- Decision: as for `-D` (BL-6159), a `-T` file that can be sought is closed and reopened by its transfer; one that
  cannot is kept as its `FileOpenResult` on `RunningTransferState`. An abandoned batch under `--libcurl` does not
  reopen it and gives it no size, as curl sizes only a regular file. No ADR: it follows BL-6159's choice.
- Not measured against real curl: lanes run on Windows, which has no FIFO. The tests use an unseekable in-memory
  stream, so they are platform-neutral.
- Filed BL-6175 (`--trace` still opens a `-T` pipe twice; `--libcurl` size of a performed pipe upload is 0) and
  BL-6176 (a first-batch `-F` pipe part is consumed at set-up).
- `Measure-CodeQuality.ps1 -Library Curl.Console`: 100% line and branch, no failing member.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: a695ff24 e5438caa 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z a first-batch -T named pipe is opened once and kept for its transfer
