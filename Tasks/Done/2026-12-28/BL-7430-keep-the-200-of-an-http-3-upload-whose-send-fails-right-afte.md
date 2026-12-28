---
id: BL-7430
title: Keep the 200 of an HTTP/3 upload whose send fails right after it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7430 — Keep the 200 of an HTTP/3 upload whose send fails right after it

## Goal

A final 2xx that an HTTP/3 upload has already received is reported when the next send fails, as it is over HTTP/2 since BL-7426.

## Context

BL-7426 (746bbda694) proved that Curl could lose a `200` over HTTP/2: the body write takes the response HEADERS and the window update, then its next write fails before the status-line read has run, and the response code is 0. `HasReceivedFinal2xx` in `Http2StreamConnection.cs` fixed it. HTTP/3 has its own stream type and was not checked, so this may turn out to need no change.

## Acceptance criteria

- [x] The Notes say, with the evidence, whether an HTTP/3 upload can lose a received 2xx in this way.
- [x] If it can, it is fixed, and a deterministic, platform-neutral unit test that fails without the fix pins it. If it cannot, a test pins that the 200 is reported.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

It can, in a narrower way than HTTP/2. A body slice's failed write does not throw once a head has arrived
(`Http3StreamConnection.IsWrittenAsync` keeps the failure for the read of the response). The write that does throw is
the empty FIN write of `EndRequestAsync`, sent after a body of unknown length: a QUIC connection that has idled out
fails it with exit 55 (`QuicHandshakeFailures.IdleTimeout`). `SendBodyBefore2xxAsync` then holds that failure only
when `AnsweredWithFinal2xx` is true, and that was true only once the wait's own read of the status line had run, so a
`200` the body write had already taken could be lost. Fixed as in BL-7426: `Http3StreamConnection.HasReceivedFinal2xx`
answers at once. `Http3ContinueWaitFinal2xxTests` forces the order (head taken by the held-up write, then the ending
write fails, no status line read) and fails for `200` without the fix. Gates:
`Curl.Original.Protocol.Http.UnitLibrary` 100/100, 0 failing members.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: ecc89827 fab50b66 c271975f.
- 2026-12-27: Doing -> Done. CI run 52086442952 passed
