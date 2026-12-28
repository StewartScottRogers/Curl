---
id: BL-7556
title: Keep append writes unbuffered for a path that holds ..
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/PathAsGivenFiles.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7556 — Keep append writes unbuffered for a path that holds ..

## Goal

Two transfers that append to one file under a path with `..` keep every write, as ADR-1520 asks.

## Context

Found by the shift-end review (ADR-0710) of 832c1f30ea...3edc6eb562 on 2026-12-28 (error handling reviewer), by reading; off Windows. `OpenForAppend` sets `BufferSize = 0`, `OpenAsGiven` does not pass it on, and `PathAsGivenFiles.Open` makes a `FileStream` with .NET's 4096-byte buffer. The write then reaches the file outside `EndAppendingStream`'s lock, so under `-Z` two appends can overwrite each other without an error. The same holds for a path with a byte that is not UTF-8.

## Acceptance criteria

- [x] The buffer size reaches the `FileStream` for every open that goes to the kernel as given; two interleaved appenders keep every write.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Confirmed by the test: the appenders lost writes while the buffer size was not passed on. `PathAsGivenFiles.Open` now takes it; a handle's FileStream refuses 0, so 0 becomes 1, which makes no buffer.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e6f8e87c 40307d67 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52391177585 passed
