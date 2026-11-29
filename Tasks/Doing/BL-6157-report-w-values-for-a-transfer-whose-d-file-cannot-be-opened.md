---
id: BL-6157
title: Report -w values for a transfer whose -D file cannot be opened as curl does: xfer_id -1 and an empty url
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.WriteOut.cs, Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console.UnitTests/CurlCommandRunnerHeaderFileWriteOutTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6157 — Report -w values for a transfer whose -D file cannot be opened as curl does: xfer_id -1 and an empty url

## Goal

`-w` after a `-D` file that cannot be opened prints the same values as curl 8.22.0, serial and under `-Z`.

## Context

Found by BL-6145 (measured 2026-11-29, `/ucrt64/bin/curl.exe` 8.22.0, port 1 refusing). With
`-w '%{xfer_id} %{conn_id} %{url} %{url_effective} %{scheme}'`, the failing transfer prints under curl `-1 -1` with
`%{url}`, `%{url_effective}` and `%{scheme}` empty, serial (`-sS -D nodir/h U/a`) and under `-Z`; Curl prints
`0 0 U/a U/a http`. Each other transfer of an abandoned `-Z` first batch
(`-Z -sS -w W U/1 --next -sS -w W -D nodir/h U/2`) keeps its number and URL under curl, with `%{conn_id}` -1 and
`%{scheme}` empty; Curl prints its number as `%{conn_id}` and `http`. See `ReportCannotOpenHeaderFileAsync`,
`ReportSkippedAsync` and `LostItsTransferNumberToUnopenedFile` in `Curl.Console`.

## Acceptance criteria

- [ ] Both command lines give the same `-w` bytes as curl 8.22.0.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 31c15094 6062d7e5 3d836d5e.
