---
id: BL-6157
title: Report -w values for a transfer whose -D file cannot be opened as curl does: xfer_id -1 and an empty url
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Console/CurlCommandRunner.WriteOut.cs, Curl.Console/CurlCommandRunner.HeaderOutput.cs, Curl.Console/CurlCommandRunner.ParallelSkippedTransfers.cs, Curl.Console/CurlCommandRunner.ConnectionIds.cs, Curl.Console/RunningTransferState.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerHeaderFileWriteOutTests.cs, Curl.Output.UnitLibrary/TransferWriteOutVariables.cs, Curl.Output.UnitTests/TransferWriteOutVariablesJsonTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] Both command lines give the same `-w` bytes as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 against Git for Windows curl 8.22.0 (Schannel). The transfer whose `-D` file (or its
  `--create-dirs` directory) cannot be opened prints `%{xfer_id}` and `%{conn_id}` -1 and no URL, URL part, scheme,
  `Referer` or file name (`%{json}`: `url` null, `url_effective` ""); `-I`, `-d`, `-X`, `-T`, `-e` and `-o` change
  nothing. Each other transfer of an abandoned `-Z` first batch keeps its number, URL and `-o` name, with
  `%{conn_id}` -1 and no scheme or `Referer`; a `-T` or `-F` batch printed the `-e` `Referer`, fixed the same way.
- No ADR: this matches measured curl and decides nothing.
- `touches` widened to `RunningTransferState.cs`, `CurlCommandRunner.ConnectionIds.cs`, `Curl.Console/CLAUDE.md`,
  and `Curl.Output`'s `TransferWriteOutVariables.cs` with its JSON tests (`GivenUrlWasNeverSet`, for `"url":null`);
  no task in Doing named any of them.
- The one command line then still differing from curl's `-w` bytes is `-Z --fail-early` skips: filed as BL-6160.
  (`%{json}`'s `curl_version` differs as it did before this task.)
- Quality run (`Curl.Console`, `Curl.Output.UnitLibrary`): 100% line and branch; it found `ReportWriteOutInfo` at
  complexity 12, then split into `ReportedTransferId` and one condition; build and fast tests rerun green.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 31c15094 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. -w after a -D file that cannot be opened prints curl 8.22.0's values, serial and under -Z
