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
completed:
---
# BL-6768 - file:// follows curl 8.24.0: range checks, premature EOF, read errors and timeouts

## Goal

Downloads from file:// reject a range beyond the file, cap a range at the file end, report premature EOF and read errors, and honour the transfer timeout, so test1020 and test1558 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `file: reject a -Y range larger than the file [67]`, `file: cap range download size at the remaining file length [384]`, `file: detect premature EOF during downloads [321]`, `file: report download read errors [314]`, `file: honor transfer timeouts [373]` and `file: report upload close errors [361]`.

Measured: test1020 (changed) adds `-r -23 file://...` after `-r -9` on a file shorter than 23 bytes: upstream exits 36 and prints nothing for it; Curl prints the whole file again. test1558 (changed) now loops `CURLOPT_RANGE` `2-99` then `6-99` over `hello\n` and prints `llo`, `Range 2-99: 4`, `Range 6-99: 0` (CURLINFO_CONTENT_LENGTH_DOWNLOAD_T), then checks a file truncated while it is read and a 200 ms-per-write timeout. The port `Lib1558.cs` still has the 8.23.0 body and prints `hello`: port 8.24.0's `lib1558.c` first, then fix what it shows in the file handler.

## Acceptance criteria

- [ ] `Lib1558.cs` ports curl 8.24.0 `tests/libtest/lib1558.c` (ranges 2-99 and 6-99, the truncating write callback and the slow write callback).
- [ ] test1020 passes (second transfer exit 36, stdout holds the first transfer only) and test1558 passes.
- [ ] Cases 1020 and 1558 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b27065a7 d2f4473c 937bca7a 095c3e65 b1ad44ec.
