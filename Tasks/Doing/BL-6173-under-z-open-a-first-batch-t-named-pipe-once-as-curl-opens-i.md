---
id: BL-6173
title: Under -Z open a first-batch -T named pipe once, as curl opens it
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CurlCommandRunner.UrlSetup.cs, Curl.Console/RunningTransferState.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelUploadPipeTests.cs, Curl.Console.UnitTests/InMemoryFileSystem.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] A unit test in `Curl.Console.UnitTests` shows a first-batch `-T` file that cannot be sought opened for reading once, its bytes given to the transfer.
- [ ] A kept stream no transfer takes, as in an abandoned batch, is closed, as pinned by a unit test.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: a695ff24 e5438caa 3d836d5e.
