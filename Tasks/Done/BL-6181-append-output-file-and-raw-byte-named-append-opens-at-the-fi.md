---
id: BL-6181
title: Append %output{>>file} and raw-byte-named append opens at the file's current end
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6174]
touches: [Curl.Console/DiskWriteOutFileOpener.cs, Curl.Console/RawByteFileName.cs, Curl.Console.UnitTests/Cgr016WriteOutFileNameTests.cs, Curl.Console.UnitTests/Cgr016OutputFileTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6181 — Append %output{>>file} and raw-byte-named append opens at the file's current end

## Goal

`%output{>>file}` and an append open of a raw-byte file name write each write at the file's current end.

## Context

BL-6174 (ADR-1520) made `PhysicalFileSystem`'s append open return `EndAppendingStream`
(`Curl.Core.UnitLibrary/FileSystem`, visible to the `curl` assembly). Two Console opens still keep their
own position: `DiskWriteOutFileOpener.OpenThroughFileStream` uses `FileMode.Append`, and `RawByteFileName`
(off Windows) seeks to the end once at open, which a `-D`, `-o` or `%output` name holding a raw byte takes.

## Acceptance criteria

- [x] Tests show two append opens through each of the two paths, written one after the other, leaving both
      writes in the file (the raw-byte one off Windows only).
- [x] `dotnet build` is clean, the fast tests pass and the coverage gates of `Curl.Console` hold.

## Notes

- Both Console append opens now return Core's `EndAppendingStream` over an unbuffered `FileStream`, as
  `PhysicalFileSystem` does. This applies ADR-1520, so no new ADR.
- `DiskWriteOutFileOpener` opens an append with `FileMode.OpenOrCreate` (not `Append`) and no buffer. The raw
  open uses buffer size 1, which .NET treats as unbuffered on every runtime; a truncating open is unchanged.
- Tests: `TryOpen_TwoAppendOpensThroughFileStreamWrittenInTurn_KeepBothWrites` (all platforms) and
  `OpenUnderRawBytes_TwoAppendOpensWrittenInTurn_KeepBothWrites` (excluded on Windows, so skipped in this
  lane and first run by CI). Its name is valid UTF-8 because macOS refuses any other; the open takes bytes.
- Measured 2026-11-29: build clean, fast tests exit 0, `Measure-CodeQuality.ps1 -Library Curl.Console`
  100% line and branch, highest complexity 10, 0 failing members.
- Follow-up BL-6185: the raw open asks the length of a file that cannot seek (older than this task).

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 390d9814 f57b4c1e.
- 2026-11-29: Doing -> Done. %output{>>file} and raw-byte-named append opens write each write at the file's current end
