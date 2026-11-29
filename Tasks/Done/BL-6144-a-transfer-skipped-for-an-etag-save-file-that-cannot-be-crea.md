---
id: BL-6144
title: A transfer skipped for an --etag-save file that cannot be created before --next: curl performs its URL, Curl performs the next one
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console/CurlCommandRunner.TransferReport.cs, Curl.Console/CurlCommandRunner.OptionGroups.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagSkippedTransferTests.cs, Curl.Console/CurlCommandRunner.cs, Curl.Console/CurlCommandRunner.UrlGlobbing.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console/CurlCommandRunner.ParallelEnd.cs, Curl.Console/RunningTransferState.cs, Curl.Console/CLAUDE.md, Curl.Console.UnitTests/CurlCommandRunnerEtagTests.cs, Curl.Cli.UnitLibrary/CommandLineOptions.cs, Curl.Cli.UnitLibrary/UrlOutput.cs, Documentation/Planning/Decisions/README.md, Curl.Cli.UnitTests/CommandLineOptionsTakingOverUrlTests.cs, Curl.Engine.UnitLibrary/TransferPerformer.cs, Curl.Engine.UnitTests/TransferPerformerTransferIdTests.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6144 — A transfer skipped for an --etag-save file that cannot be created before --next: curl performs its URL, Curl performs the next one

## Goal

After a transfer skipped for an `--etag-save` file that cannot be created, with more groups after `--next`, Curl
performs the same URL, with the same output and `--libcurl` source, as curl 8.22.0.

## Context

Measured by BL-6133 (2026-11-29) with `/ucrt64/bin/curl.exe` 8.22.0, port 1 refusing:
`--libcurl lc.c -sS --etag-save nodir/x U/a --next -sS -w '[%{url}]\n' U/b` makes one connection, prints
`[U/a]` (the second group's `-w`, the first group's URL), exits 7 and its source names `U/a` with
`curl_easy_perform`; Curl performs and names `U/b`. With `--next -sS U/b U/c` curl's source again names only
`U/a`. Under `-Z` (`-Z --etag-save nodir/x U/a --next -sS -T nofile U/b`) curl exits 7 and writes `U/a`'s
option lines; Curl exits 26. Start at `PrepareEtagFilesAsync` in `Curl.Console/CurlCommandRunner.EtagFiles.cs`; use a
loopback server (`Record-CurlExchange.ps1`) to see which requests are sent and with which group's options.

## Acceptance criteria

- [x] The serial repros give the same requests, stdout, exit code and `--libcurl` bytes as curl 8.22.0.
- [x] The `-Z` repro matches curl or is filed as its own task.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Cause (curl 8.22.0 `src/tool_operate.c`, confirmed by measurement): a skip returns before the URL cursor moves,
  and `single_transfer_cleanup` does not reset it, so the next group transfers the skipped URL with its own
  options and never its own URLs. Copied; ADR-1509.
- Measured with `Record-CurlExchange.ps1` against `C:\Program Files\Git\ucrt64\bin\curl.exe` 8.22.0, then compared
  with Curl: the three task repros (port 1), two to four groups with one or two skips, `-T` with and without `-g`,
  and `-Z` with the skip in and past the first batch. Requests, stdout, exit code, files written and `--libcurl`
  bytes are identical; stderr differs only in measured times and speeds. The `-Z` repro matches (exit 7).
- Touches widened for `Curl.Cli` (`CommandLineOptions.TakingOverUrlOf`, `UrlOutput`), `Curl.Engine`
  (`TransferPerformer.ReturnTransferId`) and more runner files; no task in Doing named them.
- The skipped glob URL's second, URL-less transfer is filed as BL-6157.
- Gates: build clean, fast tests green after one fix to a new test, `dotnet format` clean on the changed files,
  `Measure-CodeQuality.ps1 -Library Curl.Console, Curl.Cli.UnitLibrary, Curl.Engine.UnitLibrary` 0 failing members.
  CI on Linux and macOS: the new tests use no platform path, error text or certificate.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 718ba228 2c5059ef 6062d7e5 3d836d5e.
- 2026-11-29: Doing -> Done. the group after a skipped --etag-save transfer performs the skipped URL with its own options, as curl 8.22.0 does
