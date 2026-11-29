---
id: BL-6162
title: After a skipped --etag-save transfer of a glob URL, curl also fails a transfer with no URL (exit 3); Curl does not
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6144]
touches: [Curl.Console/CurlCommandRunner.UrlGlobbing.cs, Curl.Console.UnitTests/CurlCommandRunnerEtagSkippedTransferTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6162 — After a skipped --etag-save transfer of a glob URL, curl also fails a transfer with no URL (exit 3); Curl does not

## Goal

After skipping a transfer of a URL that globs to several URLs, with a group after `--next`, Curl gives the same
requests, stdout, stderr, exit code and `--libcurl` bytes as curl 8.22.0.

## Context

Measured by BL-6144 (2026-11-29) with Git for Windows' `ucrt64` curl 8.22.0 and `Record-CurlExchange.ps1`:
`--libcurl lc.c -sS --etag-save nodir/x -H 'X-G: 1' -w '1[%{url}]\n' 'U/{a,a2}' --next -sS -H 'X-G: 2'
-w '2[%{url} %{urlnum} %{xfer_id}]\n' U/b U/c` requests `/{a,a2}` as written with `X-G: 2`, prints
`2[U/{a,a2} 0 0]`, then prints `curl: (3) URL using bad/illegal format or missing URL` and `2[ 0 0]`, writes two
`curl_easy_perform` lines and exits 3. Curl (ADR-1509) makes the first transfer only and exits 0. The cause in
`src/tool_operate.c`: the glob's URL count outlives the skip, so `create_single` adds a second `per_transfer`
before `select_next_url` finds no URL for it.

## Acceptance criteria

- [ ] The repro gives the same requests, stdout, stderr, exit code and `--libcurl` bytes as curl 8.22.0.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] ADR-1509's "Not copied yet" section states what is true afterwards.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 2743576a 6062d7e5 584a4d46 3d836d5e.
