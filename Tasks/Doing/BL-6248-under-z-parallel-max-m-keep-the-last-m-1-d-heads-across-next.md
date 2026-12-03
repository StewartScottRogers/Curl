---
id: BL-6248
title: Under -Z --parallel-max M keep the last M+1 -D heads across --next groups, as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/RunningTransferState.cs, Curl.Console.UnitTests/ParallelMaxDumpHeaderTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6248 — Under -Z --parallel-max M keep the last M+1 -D heads across --next groups, as curl 8.23.0 does

## Goal

Under `-Z --parallel-max M`, a `-D` file shared across `--next` groups holds the heads curl 8.23.0
leaves in it: those of the last M+1 groups.

## Context

This is a follow-up to BL-6235 (fitness finding STD-275, commit `ad104e1d2e`). BL-6235 made
default `-Z` keep every group's heads. Under `-Z`, only the first open of a `-D` name truncates
the file, and later opens append.

The BL-6235 lane measured curl 8.22.0 and 8.23.0 (Git for Windows,
`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1.2\ucrt64\bin\curl.exe`) with three `--next`
groups sharing one `-D` file, answering 201, 202 and 203:

- With `--parallel-max 1`, curl keeps 202 and 203.
- With `--parallel-max 2`, curl keeps the last three heads.

That fits a rule of "the last M+1 groups". Curl still keeps only the last head under
`--parallel-max 1`.

It probably comes from how curl sets up transfers beyond the first batch: each transfer added
after the batch reopens the file, and the one added when the first finishes truncates again.
Read `src/tool_operate.c` (parallel transfer setup) and `src/tool_cb_hdr.c` at `curl-8_23_0`
for the exact rule, and measure it with `Record-CurlExchange.ps1` before pinning anything.

## Acceptance criteria

- [ ] With three `--next` groups sharing one `-D` file under `-Z`, `ParallelMaxDumpHeaderTests` pins the heads curl 8.23.0 leaves for `--parallel-max 1` (202, 203) and for `--parallel-max 2` (all three), as measured and recorded in Notes.
- [ ] BL-6235's `ParallelDumpHeaderAcrossNextGroupsTests` still pass, so default `-Z` keeps all heads.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Console.UnitTests`.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: d47af3e4 158b8c9e a87ff37d.
