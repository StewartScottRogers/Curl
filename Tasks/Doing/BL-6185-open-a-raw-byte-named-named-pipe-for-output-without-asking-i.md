---
id: BL-6185
title: Open a raw-byte-named named pipe for output without asking its length
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/RawByteFileName.cs, Curl.Console.UnitTests/Cgr016OutputFileTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6185 — Open a raw-byte-named named pipe for output without asking its length

## Goal

Off Windows, an output open of a raw-byte-named named pipe (any file that cannot seek) answers an open file
instead of throwing.

## Context

`RawByteFileName.OpenUnderRawBytes` (CGR-016, ADR-0920) returns `FileOpenResult.Opened(stream, stream.Length, null)`,
and `FileStream.Length` throws `NotSupportedException` for a file that cannot seek. Seen reading the code in
BL-6181; not run off Windows.

## Acceptance criteria

- [ ] A test off Windows opens a named pipe through `RawByteFileName.OpenUnderRawBytes` in both the truncate
      and append modes, with a reader attached, and gets an open result with length 0.
- [ ] `dotnet build` is clean, the fast tests pass and the coverage gates of `Curl.Console` hold.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 305cf945 f57b4c1e.
