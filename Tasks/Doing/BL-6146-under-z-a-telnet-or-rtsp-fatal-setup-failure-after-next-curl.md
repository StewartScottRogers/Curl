---
id: BL-6146
title: Under -Z a telnet or rtsp fatal setup failure after --next: curl exits 7 and --libcurl writes every option line; Curl exits 48 or 43
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs, Curl.Console/CurlCommandRunner.ParallelFatalSetup.cs, Curl.Console/ParallelRun.cs, Curl.Console.UnitTests/CurlCommandRunnerLibcurlTests.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelFatalSetupTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] Both repros, with and without `--next`, give the same exit code and `--libcurl` bytes as curl 8.22.0.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: b1e4a7f5 6062d7e5 3d836d5e.
