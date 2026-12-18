---
id: BL-6768
title: file:// follows curl 8.24.0: range checks, premature EOF, read errors and timeouts
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitTests, Conformance/LibTest/Curl.Conformance.LibTest.UnitLibrary/Lib1558.cs, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests/Lib1551To1559Tests.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6768 - file:// follows curl 8.24.0: range checks, premature EOF, read errors and timeouts

## Goal

Downloads from file:// reject a range beyond the file, cap a range at the file end, report premature EOF and read errors, and honour the transfer timeout, so test1020 and test1558 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `file: reject a -Y range larger than the file [67]`, `file: cap range download size at the remaining file length [384]`, `file: detect premature EOF during downloads [321]`, `file: report download read errors [314]`, `file: honor transfer timeouts [373]` and `file: report upload close errors [361]`.

Measured: test1020 (changed) adds `-r -23 file://...` after `-r -9` on a file shorter than 23 bytes: upstream exits 36 and prints nothing for it; Curl prints the whole file again. test1558 (changed) now loops `CURLOPT_RANGE` `2-99` then `6-99` over `hello\n` and prints `llo`, `Range 2-99: 4`, `Range 6-99: 0` (CURLINFO_CONTENT_LENGTH_DOWNLOAD_T), then checks a file truncated while it is read and a 200 ms-per-write timeout. The port `Lib1558.cs` still has the 8.23.0 body and prints `hello`: port 8.24.0's `lib1558.c` first, then fix what it shows in the file handler.

## Acceptance criteria

- [x] `Lib1558.cs` ports curl 8.24.0 `tests/libtest/lib1558.c` (ranges 2-99 and 6-99, the truncating write callback and the slow write callback).
- [x] test1020 passes (second transfer exit 36, stdout holds the first transfer only) and test1558 passes.
- [x] Cases 1020 and 1558 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done against curl 8.24.0 `lib/file.c` (`file_do`, `file_read`, `file_check_eof`, `file_upload`):

- A suffix range longer than the file is exit 36 `Offset (-N) was beyond file size (L)`; it is also exit 36 on a source whose size reads zero (curl compares with `st_size`). A range ending past the file is cut at its end (already so).
- The download read size is one byte less than `CURLOPT_BUFFERSIZE` (new `ITransferContext.ReceiveBufferSize`, default 102400, the tool's; `Libcurl` default is 16384), clamped 1024 to 10 MB, so the lib1558 timeout transfer sees one 1023-byte write per read. The handler no longer hard-codes 102399.
- A download read failure is exit 26 (was: end of file, exit 0, BL-976); a source that shrank after it was opened and ended short is exit 18 `File ended before the expected size`.
- `-m` is checked after every chunk written, download and upload: exit 28 `File transfer timed out`. A failed close of an upload destination is exit 23 when the upload had not failed.
- `CURLINFO_CONTENT_LENGTH_DOWNLOAD_T` after a range is the window length (new `TransferReport.ExpectedDownloadSize`, used by `TransferInfoFromReport.FileLengthOf`).
- A `Libcurl` handle with no tool inputs now parses `CURLOPT_RANGE` for the handler (`ManagedEasyTransfer.RangeOf`); before it a `file://` transfer with `CURLOPT_RANGE` failed with exit 33.
- Cases 1020 and 1558 are on the ratchet. Unit tests: `FileDownloadCurl824Tests` (File), `ManagedEasyTransferTests.FileRange` and a `FileLengthOf` case (Engine), `Lib1558` tests (LibTest), `ReceiveBufferSize` forwarding (Abstractions).
- `Measure-CodeQuality.ps1 -Library` runs every test project that reaches the library (about a hundred), so the gates were read from per-project Cobertura reports of the changed libraries instead: no changed member is under 100% line or branch or over complexity 10.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b27065a7 d2f4473c 937bca7a 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. file:// follows curl 8.24.0: range checks, premature EOF, read errors, timeouts, close errors; cases 1020 and 1558 pass
