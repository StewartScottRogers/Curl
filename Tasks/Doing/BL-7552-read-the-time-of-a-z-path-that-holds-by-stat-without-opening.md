---
id: BL-7552
title: Read the time of a -z path that holds .. by stat, without opening the file
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/DiskDataFileReader.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/PathAsGivenFiles.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7552 — Read the time of a -z path that holds .. by stat, without opening the file

## Goal

Off Windows, `-z` with a path that holds `..` takes the file's time from a stat call, as curl does, whether or not the file can be opened.

## Context

Found by the shift-end review (ADR-0710, code reviewer) of 832c1f30ea...3edc6eb562 on 2026-12-28, by reading; nothing was run.

`DiskDataFileReader.ReadLastWriteTimeUtcByStat` (line 258) opens the file with `files.OpenRead(path)` when `files.NeedsKernel(path)`. So `-z ../somedir` (a directory) and `-z ../file` (a file the user may stat but not read) warn and send no `If-Modified-Since`, and `-z ../fifo` probably blocks. The same inputs without `..` work.
ADR-2007 asks that the path reach the kernel unnormalised, not that the file be opened.

In the same file family, `PathAsGivenFiles.FailureFor` (line 247) returns an `IOException` without an `HResult`, so `FileOpenFailure.StatusFor` loses ENOTDIR, EEXIST and ENAMETOOLONG: `--etag-compare ../afile/x` with a regular file `afile` warns `Invalid argument` instead of `Not a directory`.
`PathAsGivenFilesTests.Open_WhenTheKernelRefuses_FailsAsFileStreamDoes` compares only the exception's type.

## Acceptance criteria

- [ ] `-z` with `..` in the path and a directory, an unreadable file and a FIFO behaves as curl 8.24.0 does on Linux, measured; no file is opened for it.
- [ ] A path with `..` under a regular file, an existing one and a too long one give the reason curl gives, and the test named above also checks the `HResult`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 567d7a98 f2b40cf5 c271975f efc6e1b7.
