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
completed:
---
# BL-7385 — Hold an HTTP/1.1 download under --limit-rate to the reads curl 8.24.0 makes, so a timeout counts and writes 3072 bytes at 1K

## Goal

An HTTP/1.1 download held by `--limit-rate` reports and writes what curl 8.24.0 does at a `-m` timeout.

## Context

Measured in BL-7273 (2026-12-24, curl 8.24.0 for Windows, loopback server, 300000-byte body): `curl -sS -m 3 --limit-rate 1K -o out -w "%{size_download}"` gives 3072 and an `out` of 3072 bytes; Curl gives 65536 and 4096. curl reads no more than the rate allows; Curl reads 64 KiB and lets `RateLimitedStream` split the write (ADR-1939 covers HTTP/2 only).

## Acceptance criteria

- [ ] A unit test pins the counter, the message and the bytes written at the timeout.
- [ ] The built curl and curl 8.24.0 give the same three numbers for the command above.

## Notes

Lane 7 wrote an unbuilt, untested draft on 2026-12-26 before Stewart put syslog first: the commit `wip: unverified drafts of BL-7385 and BL-7245` on branch `lane-work/lane-7` (that branch is overwritten by lane 7's next save).

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 052b874a 8df8d56d.
