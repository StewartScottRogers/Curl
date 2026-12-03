---
id: BL-6248
title: Under -Z --parallel-max M keep the last M+1 -D heads across --next groups, as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/ParallelTransferQueue.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/RunningTransferState.cs, Curl.Console.UnitTests/ParallelMaxDumpHeaderTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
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

- [x] With three `--next` groups sharing one `-D` file under `-Z`, `ParallelMaxDumpHeaderTests` pins the heads curl 8.23.0 leaves for `--parallel-max 1` (202, 203) and for `--parallel-max 2` (all three), as measured and recorded in Notes.
- [x] BL-6235's `ParallelDumpHeaderAcrossNextGroupsTests` still pass, so default `-Z` keeps all heads.
- [x] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Console.UnitTests`.

## Notes
Measured with curl 8.23.0 (Git for Windows, Schannel) against a loopback HttpListener server that echoes the path in X-N, `-Z --parallel-max M`, one `-D h.txt` per --next group: M=1 keeps the last 2 heads (N=3..10), M=2 the last 3 (N=3..10), M=3 the last 4 (N=4..8), M=4 the last 5 (N=5..; real-network timing is noisy past that, e.g. M=3 N=10 gave 3, M=4 N=8 gave 3).
Rule (src/tool_operate.c, curl-8_23_0): setup_headerfile() runs in create_transfer(), and opens "wb" (then closes) for the first transfer of an option group (per->prev->config != config), then "ab" for the transfer's own handle. add_parallel_transfers() calls create_transfer() for the next transfer right after adding each one, before any perform. So M+1 transfers are set up before the first perform; every transfer set up later (one per slot freed) truncates the file, wiping the heads of the transfers that finished before it, while the M transfers added but not yet performed have written nothing. Survivors: the last M+1.
Fix: a transfer set up past the first batch truncates its group's -D file (TruncateHeaderFileAtLaterSetUpAsync, called from SetUpHeaderFileAndStartNowInParallelAsync) and its own open appends; the transfer just added is held until the queue next waits for one to end, one released per wait in added order (ParallelTransferQueue.HoldAddedTransferUntilPolled), only when a later group dumps to a -D file. A later set-up whose truncating open fails is left to the transfer's own open, which reports it (curl would abort the run there; not modelled). touches widened with CurlCommandRunner.ParallelStart.cs and ParallelTransferQueue.cs.
Tests: ParallelMaxDumpHeaderTests (15 cases: M=1/2/3 matrix, other file names, one group, -D -, unseekable, untruncatable); ParallelDumpHeaderAcrossNextGroupsTests still pass. Curl.Console.UnitTests 3613 passed, 41 skipped, 0 failed; whole solution builds with -warnaserror, 0 warnings. Measure-CodeQuality.ps1 -Library Curl.Console: 100% line, 100% branch, 0 failing members (worst CRAP 10). --ai-help does not describe -D truncation, so unchanged.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: d47af3e4 158b8c9e a87ff37d.
- 2026-12-03: Doing -> Done. Under -Z --parallel-max M a shared -D file keeps the last M+1 heads as curl 8.23.0 does
