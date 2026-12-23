---
id: BL-7127
title: Treat a final reply head cut off by the peer's close as complete, as curl does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7127 — Treat a final reply head cut off by the peer's close as complete, as curl does

## Goal

A `ws` or HTTP/1.1 reply whose final head the peer's close cuts off ends as curl 8.24.0 ends it.

## Context

Found in BL-7013 (ADR-1756). Measured against the official curl 8.24.0 Windows build on a loopback stand-in that sends the bytes and closes: `HTTP/1.1 101 Sw\r\n` alone, `HTTP/1.1 200 OK\r\nX: y\r\n`, and a `103` followed by `HTTP/1.1 101 Sw\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n` all exit 0 with every line in `-D`; over HTTP/1.1 the `101` cases do the same. Curl exits 52, `Empty reply from server`, in each. Not measured: a close in the middle of a line, or with a status other than 101 and 200.

## Acceptance criteria

- [x] The cases above give curl 8.24.0's exit code, `-w` line, stderr and `-D` file through `curl.exe`, over `ws` and HTTP/1.1.
- [x] A close in the middle of a header line, and a cut head with status 404, are measured on 8.24.0 and matched.
- [x] A focused unit test in each changed library's `.UnitTests` project, seen to fail first.

## Notes

Done in 1aba7abbc5 (ADR-1778). Cause: `ws` failed every close before the empty line with 52, and HTTP did so for every cut `101` and cut interim head, and let `-f` fail a cut head. Re-measured on 8.24.0: the context's `103` plus cut `101` with `Upgrade` and `Connection` is exit 52, not 0; a `103` plus cut status line alone is 0. Curl matches the measurement. Left over: BL-7139.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 53c3d3b3 696398c3 9382e6d3.
- 2026-12-23: Doing -> Done. CI run 51294834565 passed on Windows, Linux and quality; macOS tests are skipped
