---
id: BL-6143
title: --libcurl under -Z omits --etag-compare's If-None-Match header for a transfer of an abandoned first batch
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6133]
touches: [Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs, Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Console.UnitTests/CurlCommandRunnerLibcurlTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6143 — --libcurl under -Z omits --etag-compare's If-None-Match header for a transfer of an abandoned first batch

## Goal

Under `-Z` with `--etag-compare`, the `--libcurl` source after an abandoned first batch is byte-identical to curl
8.22.0's.

## Context

Measured by BL-6133 (2026-11-29) with `/ucrt64/bin/curl.exe` 8.22.0:
`-Z -sS --libcurl lc.c --etag-compare noetag -T nofile http://127.0.0.1:1/a` writes 1168 bytes, with the
`If-None-Match` header list; Curl writes 951, without it. `RecordAbandonedLibcurlTransferAsync` in
`Curl.Console/CurlCommandRunner.AbandonedBatchLibcurl.cs` sets no `IfNoneMatchHeaders`; `PrepareEtagFilesAsync` shows how a performed
transfer gets them (watch for its warning lines, which curl may print here too).

## Acceptance criteria

- [ ] The repro writes the same `--libcurl` bytes and stderr as curl 8.22.0.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9182b53a 6062d7e5 3d836d5e.
