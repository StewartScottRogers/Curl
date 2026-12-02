---
id: BL-6146
title: Under -Z a telnet or rtsp fatal setup failure after --next: curl exits 7 and --libcurl writes every option line; Curl exits 48 or 43
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs, Curl.Console/CurlCommandRunner.ParallelFatalSetup.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerLibcurlTests.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFatalSetupTests.cs, Curl.Console/CurlCommandRunner.Libcurl.cs, Curl.Console/CurlCommandRunner.ParallelFirstBatch.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/FatalSetupCandidate.cs, Curl.Console.UnitTests/CurlCommandRunnerFatalErrorTests.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-12-02
---
# BL-6146 — Under -Z a telnet or rtsp fatal setup failure after --next: curl exits 7 and --libcurl writes every option line; Curl exits 48 or 43

## Goal

Under `-Z`, a fatal `telnet` or `rtsp` setup failure gives curl 8.22.0's exit code and `--libcurl` source, also
when it is in a group after `--next`.

## Context

Measured by BL-6133 (2026-11-29) with `/ucrt64/bin/curl.exe` 8.22.0, port 1 refusing:
`-Z -sS --libcurl lc.c U/ok --next -sS -t BOGUS=1 telnet://127.0.0.1:1` and
`... --next -sS -H 'Session: 1' rtsp://127.0.0.1:1/` exit 7 under curl, which writes both transfers' option lines
(`CURLOPT_TELNETOPTIONS` / `CURLOPT_HTTPHEADER` included) and no perform; Curl exits 48 / 43 and writes no option
line. `RecordAbandonedLibcurlTransferAsync` in `Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs` notes nothing for a batch a
fatal failure abandoned, because `ParallelRun.AbandonFirstBatchOnFatalFailureAsync` reports the failing transfer
first while curl writes the source in set-up order; also measure the same failure without `--next`.
`RunAsync_LibcurlInParallelWithAFatalSetupFailureAbandoningTheFirstBatch_NotesNoTransferOfIt` pins today's source.

## Acceptance criteria

- [x] Both repros, with and without `--next`, give the same exit code and `--libcurl` bytes as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- 2026-11-29 (overtime run): built clean, all fast tests green. The max-time test now draws the parallel meter, covering the last half-covered branch (checked with a Console coverage run; the quality script was not rerun, as overtime rules say).

- 2026-11-29: Code and tests done, uncommitted (stashed by the shift). Cause: Curl judged the fault before connecting; curl meets it only after connecting. Fix: `FatalSetupCandidate` is performed first and the batch noted in `--libcurl` in set-up order (ADR-1510).
- Measured: 6 refused-port and 5 listening-server command lines were byte-identical to curl 8.22.0 (exit, stdout, stderr, lc.c). Full build, format and all fast tests were green before the last edit.
- Left: Measure-CodeQuality found 2 half-covered branches; edited (removed `StartHeldWithinMaxExceptAsync`, dropped `-sS` in the max-time test) but not yet built or tested, as the machine was too slow before the deadline. Build, run Curl.Console.UnitTests, rerun the quality script for Curl.Console, commit.
- Touched beyond `touches` (no other Doing task named them): Libcurl.cs, ParallelFirstBatch.cs, ParallelStart.cs, FatalSetupCandidate.cs, CurlCommandRunnerFatalErrorTests.cs, Curl.Console/CLAUDE.md.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b1e4a7f5 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Blocked. Stewart: dark factory timed out after 120 min and again after 30 min of overtime; see Z:\repos\Curl.logs\BL-6146-20261129-030034-L1.jsonl
- 2026-12-02: Blocked -> Doing. Criteria at claim: b1e4a7f5 6062d7e5 3d836d5e.
- 2026-12-02: Doing -> Done. Verified interactively 2026-12-02: fix already on work/dark-factory; solution build clean and its tests pass.
