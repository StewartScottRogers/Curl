---
id: BL-7429
title: Write curl's -v line for an HTTP/3 connection the server closes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7429 — Write curl's -v line for an HTTP/3 connection the server closes

## Goal

`-v` shows the reason when the server closes an HTTP/3 connection, as with curl 8.24.0.

## Context

Measured by session lane 3 on 2026-12-26 on Windows and Linux during BL-7382: a server that closes the QUIC connection (`H3_NO_ERROR` or `H3_INTERNAL_ERROR`) during an upload. Both exit 56 with
`curl: (56) ngtcp2_conn_writev_stream returned error: ERR_DRAINING`. With `-v`, curl also writes `* ngtcp2_conn_writev_stream returned error: ERR_DRAINING` before it, and Curl does not. A request without an upload was not measured.

## Acceptance criteria

- [x] `-v` is measured with curl 8.24.0 for a server that closes during an upload, before a response head and part way through a body, and Curl writes the same lines.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with curl 8.24.0 on Windows and on Linux (docker), against a `System.Net.Quic` server on this computer that
closes the connection: before a response head, after a 413 or 200 head and part of its body, each with a `-T` upload
(with and without `Expect`) and with none. Every exit 56 writes `* ngtcp2_conn_writev_stream returned error:
ERR_DRAINING` before the `curl: (56)` line, and the built Curl writes the same on both. `Http3StreamConnection.Lost`
now uses `HttpTransferException.Failf`, so every loss of the QUIC connection it reports is a `-v` line too, as curl's
`failf` writes all of them; only the draining one was measured. One difference seen beside it, in the exit code after
a complete 413, is filed as its own task. Gates: `Curl.Original.Protocol.Http.UnitLibrary` 100/100, 0 failing members.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 00d67412 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52088108707 passed
