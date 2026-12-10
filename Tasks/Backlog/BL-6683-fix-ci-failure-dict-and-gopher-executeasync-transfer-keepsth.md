---
id: BL-6683
title: Fix CI failure: dict and gopher ExecuteAsync_Transfer_KeepsTheDownloadSizeItAlreadyReported report twice the download size on Linux and macOS
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitTests/DictWriteOutTimingsTests.cs, Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitTests/GopherWriteOutTimingsTests.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6683 — Fix CI failure: dict and gopher ExecuteAsync_Transfer_KeepsTheDownloadSizeItAlreadyReported report twice the download size on Linux and macOS

## Goal

`ExecuteAsync_Transfer_KeepsTheDownloadSizeItAlreadyReported` in the Dict and Gopher unit tests passes on Linux and macOS again, and dict:// and gopher:// report the right `%{size_download}` there.

## Context

CI run 48658998497 (work/dark-factory, commit fbe16dd63a, 2026-12-10) failed this test in `DictWriteOutTimingsTests.cs` and `GopherWriteOutTimingsTests.cs`: expected 17, actual 34, i.e. the download size doubled. Likely cause: BL-6654 (STD-432, telnet sizes, archived in Tasks/Done/2026-12-10) made telnet report 2 x the bytes received on Linux and macOS through `WithCurlsSizes` in `TelnetProtocolHandler` and added `TransferReport.UploadSizeIsFinal` in shared code (`TransferReport.cs`, `EndPointReportingProtocolHandler.cs`); the doubling may have leaked into a shared path, or BL-6673/BL-6680-style size changes may be involved. Find the real cause with `git log` on the shared files; the fix must keep telnet's per-platform sizes (FitnessStd432Tests) and give dict and gopher their true byte counts. Make the tests deterministic on Windows too (inject the platform flag if that is how the bug hides on Windows).

## Acceptance criteria

- [ ] The cause is named in Notes (commit and file).
- [ ] dict:// and gopher:// report the bytes received as `%{size_download}` on every platform; the two failing tests pass, and a test exercising the non-Windows branch runs on Windows too.
- [ ] Telnet's `FitnessStd432Tests` still pass.
- [ ] The Dict, Gopher, Telnet and Engine `.UnitTests` projects pass with `--filter "TestCategory!=Integration"`.

## Notes

## Log

- 2026-12-10: Created.
