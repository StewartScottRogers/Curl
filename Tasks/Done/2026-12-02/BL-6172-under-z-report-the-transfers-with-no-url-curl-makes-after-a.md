---
id: BL-6172
title: Under -Z, report the transfers with no URL curl makes after a skipped --etag-save glob URL
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6162, BL-6156, BL-6163]
touches: [Curl.Console/CurlCommandRunner.NoUrlTransfers.cs, Curl.Console/CurlCommandRunner.ParallelStart.cs, Curl.Console.UnitTests/CurlCommandRunnerParallelNoUrlTransferTests.cs, Curl.Console/CLAUDE.md, Documentation/Planning/Decisions/ADR-1509-the-group-after-a-skipped-etag-save-transfer-transfers-the-skipped-url.md, Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] Both command lines give the same requests, stdout, stderr, exit code and `--libcurl` bytes as curl 8.22.0.
- [x] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [x] ADR-1509's "Not copied yet" section states what is true afterwards.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 on Windows against Git for Windows `ucrt64` curl 8.22.0 with
  `Record-CurlExchange.ps1`: both command lines in Context and 14 variations (`--parallel-max` 1
  and 2, `--fail-early`, `-D`, a later `--etag-save` group, `-o`, `--next` chains). Curl's
  requests, stdout, stderr, exit code, `--libcurl` bytes and `-D` files are identical in all but
  the `--fail-early` first-batch variation with a 200 ms response, which is identical with a
  3000 ms one: Curl aborts a running transfer about a second after the failure (ADR-0127).
- The transfers with no URL are all set up as soon as the taking transfer is added, so they are
  held with the first batch (even past its size) and then started: one path for both.
- `-D` failure past the first batch: real curl never ends (it repeats the failing group's `-w`
  for ever; one run was stopped after 30 minutes, another after 20 seconds). Curl ends with exit
  23 instead; decided under Stewart's delegation, recorded in ADR-1509 "Not copied".
- Without `-s`, curl printed the failure lines before the meter's first lines; Curl may draw the
  meter first, as its `-Z` run does for any transfer. Not covered by this task's command lines.
- `touches` widened: `Curl.Console/CLAUDE.md`, ADR-1509 and the decisions README (no other task
  in Doing names them).
- Measure-CodeQuality -Library Curl.Console: 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ea93fa57 6062d7e5 584a4d46 3d836d5e.
- 2026-11-29: Doing -> Done. Under -Z a skipped --etag-save glob URL now gets curl's transfers with no URL: same requests, output, exit code and --libcurl bytes
