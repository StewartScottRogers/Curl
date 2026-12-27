---
id: BL-7434
title: Fail with 56 when the server closes HTTP/3 after a complete 413 stopped the upload, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7434 — Fail with 56 when the server closes HTTP/3 after a complete 413 stopped the upload, as curl does

## Goal

An HTTP/3 upload that a complete 413 stopped ends with exit 56 when the server then closes the connection, as with curl 8.24.0.

## Context

Seen beside BL-7429 on 2026-12-27, on Windows and Linux, against a `System.Net.Quic` server on the same computer:
during a 64 MB `-T` upload it sends a 413 with its body and FIN, waits 1 ms and closes the connection with
`H3_NO_ERROR`. curl 8.24.0 writes the response, then `ngtcp2_conn_writev_stream returned error: ERR_DRAINING`, exit 56
(with and without `Expect`). Curl writes the response and exits 0 with
`* shutting down connection #0`. Without an upload both exit 0. Measure how the outcome depends on the delay first: if
curl's answer is a race, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Acceptance criteria

- [ ] The case is measured again on Windows and Linux, and Curl ends with curl's exit code and lines, or a recorded reason says why not.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2d082ddd 40307d67 c271975f.
