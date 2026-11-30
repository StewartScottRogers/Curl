---
id: BL-6178
title: Open a -T named pipe once under --trace, and leave its size unknown in the --libcurl source
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6173]
touches: [Curl.Console/CurlCommandRunner.TraceFileOpening.cs, Curl.Console/CurlCommandRunner.Upload.cs, Curl.Console/CurlCommandRunner.OptionGroups.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerParallelUploadPipeTests.cs, Curl.Console.UnitTests/UploadSizedBeforeTraceTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6178 — Open a -T named pipe once under --trace, and leave its size unknown in the --libcurl source

## Goal

A `-T` named pipe is opened once under `--trace`, and the `--libcurl` source gives it no `CURLOPT_INFILESIZE_LARGE`.

## Context

Found in BL-6173 (2026-11-29), reasoned from the code, not measured (lanes run on Windows).
`SizeUploadBeforeTraceFileOpensAsync` (`CurlCommandRunner.TraceFileOpening.cs`) opens the first URL's `-T` file and closes it before the
transfer opens it, which for a FIFO off Windows ends its writer. `TransferOpeningUploadFileAsync`
(`CurlCommandRunner.Upload.cs`) puts a size of 0 in the `--libcurl` source for a stream that cannot be sought, where
curl sets a size only for a regular file.

## Acceptance criteria

- [x] A unit test shows a `-T` file that cannot be sought opened for reading once under `--trace`, its bytes uploaded.
- [x] A unit test shows the `--libcurl` source of such an upload holding no `CURLOPT_INFILESIZE_LARGE`.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- The trace sizing step now keeps an unseekable `-T` open for its transfer; every later `-T` open (serial,
  `-Z` first-batch set-up, abandoned-batch `--libcurl` size) goes through `OpenUploadFileAsync`, which takes
  it. A kept open no transfer takes (a `-D` file that cannot be opened) is closed at the run's end.
- The Context's "size of 0 in the `--libcurl` source" needed no change: `LibcurlSourceCode` writes
  `CURLOPT_INFILESIZE_LARGE` only for a size above 0, and `PhysicalFileSystem` gives an unseekable file 0.
  The second criterion's test pins it.
- Added to touches, none named by another task in Doing: `OptionGroups.cs` (run-end close),
  `ParallelFirstBatch.cs` and `ParallelSkippedTransfers.cs` (their `-T` opens), `Curl.Console/CLAUDE.md`.
- No ADR: the behaviour follows BL-6173's (open once) and changes no decision of ADR-1175. Not measured
  against real curl on a FIFO (Windows lane).
- `Measure-CodeQuality.ps1 -Library Curl.Console`: 100% line and branch, 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 169ddf57 7c0f55ff 3d836d5e.
- 2026-11-29: Doing -> Done. A -T named pipe is opened once under --trace and gives the --libcurl source no CURLOPT_INFILESIZE_LARGE.
