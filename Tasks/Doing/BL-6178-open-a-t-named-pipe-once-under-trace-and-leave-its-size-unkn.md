---
id: BL-6178
title: Open a -T named pipe once under --trace, and leave its size unknown in the --libcurl source
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6173]
touches: [Curl.Console/CurlCommandRunner.TraceFileOpening.cs, Curl.Console/CurlCommandRunner.Upload.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelUploadPipeTests.cs, Curl.Console.UnitTests/UploadSizedBeforeTraceTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] A unit test shows a `-T` file that cannot be sought opened for reading once under `--trace`, its bytes uploaded.
- [ ] A unit test shows the `--libcurl` source of such an upload holding no `CURLOPT_INFILESIZE_LARGE`.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 169ddf57 7c0f55ff 3d836d5e.
