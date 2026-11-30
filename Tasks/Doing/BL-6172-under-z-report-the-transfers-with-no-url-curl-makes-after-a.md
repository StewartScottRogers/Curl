---
id: BL-6172
title: Under -Z, report the transfers with no URL curl makes after a skipped --etag-save glob URL
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6162, BL-6156, BL-6163]
touches: [Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelNoUrlTransferTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6172 — Under -Z, report the transfers with no URL curl makes after a skipped --etag-save glob URL

## Goal

Under `-Z`, a skipped `--etag-save` URL that globs to several URLs gives the same requests, stdout,
stderr, exit code and `--libcurl` bytes as curl 8.22.0.

## Context

BL-6162 copied this without `-Z` only (`NoteSkippedGlob` remembers nothing under `-Z`; ADR-1509).
Measured 2026-11-29 (Git for Windows `ucrt64` curl 8.22.0, `Record-CurlExchange.ps1`):
`--libcurl lc.c -Z -sS --etag-save nodir/x -w '1[%{url}]\n' 'U/{a,a2}' --next -sS -w W U/b U/c
--next -sS -w '3[%{url}]\n' U/d`, with W printing
`2[url|urlnum|xfer_id|conn_id|exitcode|errormsg|...]`, requests only `/{a,a2}`, prints
`2[|0|1|-1|3|No URL set|000||||0]`, `3[]` and then the first transfer's `2[...]`, prints
`curl: (3) No URL set` twice, writes no `curl_easy_perform` line and exits 3. After
`-Z --parallel-max 1 U/1 U/2 U/3 --next` before the skip, `%{urlnum}` is 3 and `%{xfer_id}` 4.

## Acceptance criteria

- [ ] Both command lines give the same requests, stdout, stderr, exit code and `--libcurl` bytes as curl 8.22.0.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] ADR-1509's "Not copied yet" section states what is true afterwards.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ea93fa57 6062d7e5 584a4d46 3d836d5e.
