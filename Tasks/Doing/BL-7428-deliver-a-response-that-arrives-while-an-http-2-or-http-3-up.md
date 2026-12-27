---
id: BL-7428
title: Deliver a response that arrives while an HTTP/2 or HTTP/3 upload is still being sent
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7428 — Deliver a response that arrives while an HTTP/2 or HTTP/3 upload is still being sent

## Goal

The head and body of a response that arrives while an HTTP/2 or HTTP/3 upload is still being sent are written when they arrive, as curl 8.24.0 does.

## Context

Left over from BL-7382 and BL-7383, which write only a 1xx head at once. Measured by session lane 3 on 2026-12-26 on Windows and Linux: a 64 MB `-T` upload, `-H Expect:`, `-m 7`, to a server on the same computer that opens no more window.

| The server sends | curl 8.24.0 | Curl |
|---|---|---|
| HTTP/3, a 200, with or without FIN | writes head and body at once; 28 at `-m` | 28 at `-m`, with no head and no body |
| HTTP/2, a 413 without END_STREAM | stops the upload, writes head and body at once; 28 at `-m` | 28 at `-m`, with no head and no body |

Over HTTP/3 a 413 already stops the upload (ADR-1976). For HTTP/2, `Http2StreamConnection.StopsUploadAtErrorStatus` is set only once the wait for `100 Continue` has run out: setting it for a request that did not wait counts bytes that were withheld as sent,
and `FitnessStd459Tests` then fails. BL-7417 also changes how an HTTP/2 upload goes on after a 200.

## Acceptance criteria

- [ ] The cases above are measured again on Windows and Linux, and Curl writes the same heads and bodies as curl.
- [ ] `%{size_upload}` counts only what was sent.
- [ ] ADR-1976 no longer lists the late body as a consequence.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: aca4b928 8e11bbdb 99ac6f5e 40307d67 c271975f.
