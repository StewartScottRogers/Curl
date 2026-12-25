---
id: BL-7361
title: End an upload without Expect that is held up when the server answers or its TLS fails
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7361 — End an upload without Expect that is held up when the server answers or its TLS fails

## Goal

An upload sent without `Expect: 100-continue` ends as curl 8.24.0's does when the server stops reading and then answers, sends an alert or closes.

## Context

Left over from BL-7325, which fixed the same for an upload that waited for `100 Continue` first. Measured by session lane 3 on 2026-12-24 on Linux against a server on the same computer that reads the head, stops reading, and then sends what the
row says: `curl -sS -k -m 12 -H Expect: -T <64 MB file> https://127.0.0.1:<port>/` over TLS 1.2 and TLS 1.3. curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601`.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a 413 response | exit 0 with its body in 1 s | exit 28 when `-m` ends it |
| a fatal `internal_error` alert | exit 56 in 1 s | exit 28 |
| a record that does not decrypt | exit 56 in 1 s | exit 28 |
| a close, with nothing sent | exit 52 in 1 s | exit 28 |
| a HelloRequest, then a 413 or an alert (TLS 1.2) | exit 0 or 56 in 2 s | exit 28 |

Without `-m` Curl waits for as long as the server keeps the connection open. Read in the code: nothing reads the response while a body without the `Expect` wait is written, so the fault is not in TLS; plain HTTP was not measured.

## Acceptance criteria

- [ ] Curl ends as curl 8.24.0 does, with its exit code, in each row above.
- [ ] The 413 and the close are measured over plain HTTP too, and Curl does what curl does there.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5a72a7b9 4a8d9688 47f88e4b c271975f.
