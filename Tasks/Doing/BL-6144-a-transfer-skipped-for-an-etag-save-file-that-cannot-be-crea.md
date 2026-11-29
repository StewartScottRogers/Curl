---
id: BL-6144
title: A transfer skipped for an --etag-save file that cannot be created before --next: curl performs its URL, Curl performs the next one
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console/CurlCommandRunner.TransferReport.cs, Curl.Console/CurlCommandRunner.OptionGroups.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagSkippedTransferTests.cs]
requirement: none
created: 2026-11-29
completed:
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

- [ ] The serial repros give the same requests, stdout, exit code and `--libcurl` bytes as curl 8.22.0.
- [ ] The `-Z` repro matches curl or is filed as its own task.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 718ba228 2c5059ef 6062d7e5 3d836d5e.
