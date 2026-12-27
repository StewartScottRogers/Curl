---
id: BL-7385
title: Hold an HTTP/1.1 download under --limit-rate to the reads curl 8.24.0 makes, so a timeout counts and writes 3072 bytes at 1K
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7385 — Hold an HTTP/1.1 download under --limit-rate to the reads curl 8.24.0 makes, so a timeout counts and writes 3072 bytes at 1K

## Goal

An HTTP/1.1 download held by `--limit-rate` reports and writes what curl 8.24.0 does at a `-m` timeout.

## Context

Measured in BL-7273 (2026-12-24, curl 8.24.0 for Windows, loopback server, 300000-byte body): `curl -sS -m 3 --limit-rate 1K -o out -w "%{size_download}"` gives 3072 and an `out` of 3072 bytes; Curl gives 65536 and 4096. curl reads no more than the rate allows; Curl reads 64 KiB and lets `RateLimitedStream` split the write (ADR-1939 covers HTTP/2 only).

## Acceptance criteria

- [x] A unit test pins the counter, the message and the bytes written at the timeout.
- [x] The built curl and curl 8.24.0 give the same three numbers for the command above.

## Notes

Commit `fix(http): BL-7385 ...`, ADR-1983. Cause: HTTP/1.1 handed the limiter a whole read, and the limiter's clock started when the output was opened. Built curl on Windows, after the fix: 1024 at `-m 1`, 3072 at `-m 3`, 10240 at `-m 10` (one of three `-m 10` runs gave 9216), as curl 8.24.0. Linux curl 8.24.0 also gives 3072; Curl was not run on Linux. Gates: Core and Http over all consuming test projects (the one Core member then failing was BL-7245's, fixed there); Http again after the rebase, 0 failing.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 052b874a 8df8d56d.
- 2026-12-26: Doing -> Done. CI run 52054087591 passed
