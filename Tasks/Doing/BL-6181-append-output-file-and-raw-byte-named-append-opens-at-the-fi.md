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
completed:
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

- [ ] Tests show two append opens through each of the two paths, written one after the other, leaving both
      writes in the file (the raw-byte one off Windows only).
- [ ] `dotnet build` is clean, the fast tests pass and the coverage gates of `Curl.Console` hold.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 390d9814 f57b4c1e.
