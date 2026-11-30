---
id: BL-6174
title: Append each -D head at the file end when -Z transfers hold one -D file open at once
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs, Curl.Core.UnitTests/FileSystem, Curl.Core.IntegrationTests/FileSystem]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6174 — Append each -D head at the file end when -Z transfers hold one -D file open at once

## Goal

Two streams opened with `FileWriteMode.Append` on one file each write at the file's current end, so concurrent
`-Z` transfers sharing a `-D` file lose no head, as with curl's `fopen` "ab".

## Context

Found in BL-6159 (2026-11-29). `PhysicalFileSystem` maps `FileWriteMode.Append` to `FileMode.Append`, which in
.NET keeps each stream's own position from the open. Measured on Windows with two `FileStream`s opened
`Append` with `ReadWrite` sharing: the first writes `AAA` and closes, the second writes `BB`, and the file holds
`BBA`. Under `-Z` two transfers running at once open the same `-D` file and overwrite each other. curl's
`fopen(file, "ab")` appends each write at the end. Check `-o` resume and `%output{>>file}`, which share the
mode or the pattern. BCL only.

## Acceptance criteria

- [x] A test shows two append opens of one file, written one after the other, leaving both writes in the file.
- [x] `dotnet build` is clean, the fast tests pass and the coverage gates of the changed library hold.

## Notes

- `FileWriteMode.Append` now opens `OpenOrCreate`, unbuffered, as `EndAppendingStream`, which seeks to the end
  before each write under one process-wide lock (ADR-1518). Test:
  `OpenForWriteAsync_TwoAppendOpensWrittenOneAfterTheOther_KeepsBothWrites`.
- Build clean, fast tests green (115 projects), Core integration tests green, `Curl.Core.UnitLibrary` 100% line
  and branch, 0 failing members (`OpenForWriteAsync` was split to keep complexity within 10).
- Checked `-o` resume: it takes the same open, and `--retry` cutting the file back still works through the stream.
  `%output{>>file}` opens in `Curl.Console` with its own `FileMode.Append`, as does the raw-byte-name open off
  Windows seek once: filed as BL-6176.
- CI on Linux and macOS: the new tests use temporary files only and are platform-neutral.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: d9e44168 0aa7a435.
- 2026-11-29: Doing -> Done. Append opens write each write at the file's current end (ADR-1518); follow-up BL-6176.
