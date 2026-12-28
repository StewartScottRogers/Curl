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
completed: 2026-12-27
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

- [x] The cases above are measured again on Windows and Linux, and Curl writes the same heads and bodies as curl.
- [x] `%{size_upload}` counts only what was sent.
- [x] ADR-1976 no longer lists the late body as a consequence.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-27 (lane 2): Measured again with the native build of Curl and curl 8.24.0 on Windows and Linux (servers: lane 3's
  h3s.cs and Srv2.cs, and a small h2c server). All the task's cases reproduced: Curl wrote no head and no body. It now writes the
  same heads and bodies as curl (ADR-1989), also for the ADR-1950 amendment's stall, open-stall and TCP-reset cases.
- `%{size_upload}`: equal in the HTTP/2 rows (130963); over HTTP/3 both tools vary between runs in the same range (262035 to 524179).
- One run of HTTP/3 `200` with the stream left open wrote nothing (000 at `-m 5`); 30 repeats did not show it again.
- Left open: on Linux a TCP reset during the rest of an HTTP/2 upload is 55 where curl gives 18, now with the body.
  An HTTP/3 `413` that ends the stream stays exit 0 where curl waits for `-m` (ADR-1976).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: aca4b928 8e11bbdb 99ac6f5e 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52114726820 passed
