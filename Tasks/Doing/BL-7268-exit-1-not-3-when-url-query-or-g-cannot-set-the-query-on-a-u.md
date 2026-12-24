---
id: BL-7268
title: Exit 1, not 3, when --url-query or -G cannot set the query on a URL of an unknown scheme
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.UrlChecks.cs, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-23
completed:
---
# BL-7268 — Exit 1, not 3, when --url-query or -G cannot set the query on a URL of an unknown scheme

## Goal

`--url-query a` or `-G -d a` on a URL of an unknown scheme that cannot take the query exits 1, as curl 8.24.0 does.

## Context

The `foo://x y/` clause of fitness finding STD-532 (review of 2026-12-23T0615), left over when BL-7209 re-checked it. Measured 2026-12-23 with the Windows and Linux builds of `work/dark-factory` and curl 8.24.0 (`curl-8.24.0_1-win64-mingw`; on Linux `curlimages/curl:8.24.0`):

- `curl -sS --url-query a "foo://x y/" http://127.0.0.1:P/e -w "[%{exitcode}]"`: curl prints `curl: (1) Could not parse the URL, failed to set query` and `[1]`, exit 1, nothing sent. Curl prints the same text with `(3)`, `[3]`, exit 3, nothing sent.
- `curl -sS -G -d a "foo://x y/" -w "[%{exitcode}]"`: the same difference (measured on Windows).

`CurlCommandRunner.UrlChecks.cs` writes a fixed `(3)`; `CurlCommandRunner.Ipfs.cs` already writes the `(1)` line for an IPFS URL. Measure which schemes and which URL faults give 1 and which 3 before pinning.

## Acceptance criteria

- [ ] Both command lines above exit 1 with curl 8.24.0's stderr and `%{exitcode}` bytes, and nothing is sent.
- [ ] `http://a b/`, `http://127.0.0.1:99999/` and `http://a.com:1a/` with `--url-query a` still exit 3.
- [ ] A focused platform-neutral unit test in `Curl.Console.UnitTests` pins both exit codes.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5719b5f0 413b340f b6263db0 c271975f.
