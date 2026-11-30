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
completed:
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

- [ ] A test shows two append opens of one file, written one after the other, leaving both writes in the file.
- [ ] `dotnet build` is clean, the fast tests pass and the coverage gates of the changed library hold.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: d9e44168 0aa7a435.
