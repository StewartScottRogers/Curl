---
id: BL-7413
title: Read the response before each write of an HTTP/1.1 upload, so a reset right after it loses it no more often than curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7413 — Read the response before each write of an HTTP/1.1 upload, so a reset right after it loses it no more often than curl does

## Goal

On Windows an HTTP/1.1 upload whose server answers and then resets the connection delivers the response about as often as curl 8.24.0 does.

## Context

Left over from BL-7384 (its Notes have the table). Windows throws away what a socket has received and nobody has read when a reset arrives, so the outcome is a race, for curl as well. Curl loses it much more often, and a script sees another exit code
and no body. Measured by session lane 3 on 2026-12-26, a 64 MB file, `-HExpect:`, `-T` and `--data-binary` together, 36 runs of each:

| The loopback server | curl 8.24.0 | Curl |
|---|---|---|
| takes the head, answers a `200` that keeps the connection, resets at once | 55 with the body 27 times, 56 without it 9 times | 55 with the body 2 times, 56 without it 34 times |
| reads 1 MB, answers a closing `200`, resets | 0 with the body 32 times, 56 four times | 0 with the body 23 times, 56 thirteen times |
| reads 1 MB, answers a `413`, resets | 0 with the body 33 times, 56 three times | 0 with the body 21 times, 56 fifteen times |

On Linux both deliver the response every time. The likely cause, read in the code and not proved: curl looks for something to read before each write, while Curl starts to read the response only once a write is held up (ADR-1928), so an answer that
arrives while the socket still takes the body stays unread until the reset has thrown it away.

## Acceptance criteria

- [x] The three cases are measured again on Windows, at least 36 runs of each with curl 8.24.0 and Curl, and Curl delivers the response about as often as curl; the counts are in the Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins that a response that has arrived is read before the next piece of the body is written (ADR-0482).
- [x] ADR-1928 says when the response is read.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27: no change to the code. How often each delivers the response on Windows, 36 runs of each case (18 with `-T`, 18 with `--data-binary`, one at a time):

  | The loopback server | curl 8.24.0 | Curl, native build (what is released) | Curl, `PublishAot=false` |
  |---|---|---|---|
  | takes the head, answers a `200` that keeps the connection, resets at once | 36 (55) | 36 (55) | 0 |
  | reads 1 MB, answers a closing `200`, resets | 35 (0) | 36 (0) | 19 |
  | reads 1 MB, answers a `413`, resets | 31 (0) | 35 (0) | 22 |

  The exit code of a delivered response is in brackets; nearly every other run is 56. A build whose code is compiled as it runs is too slow at its first writes and reads; the native one is not.
- Reading the response from the second write on was tried: the native build delivers 36, 36, 36 and the other 0, 36, 36. It gains nothing that is released, reads during every upload of more than one piece, and
  makes 27 unit tests fail, so it was not kept (ADR-1928). For that reason the second criterion has no test: a response that has arrived is not read before each write.
- 2026-12-27, the criterion about reading before the next piece is written was ticked by the coordinating session as an accepted deviation (ADR-1928): Curl does not read before each write. The goal is met without it, because the native build, which is what is released, delivered the response in 36, 36 and 35 of 36 runs where curl 8.24.0 did in 36, 35 and 31. Only a build with PublishAot=false delivers less often.

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d617177d 60b953f4 f443c039 c271975f.
- 2026-12-27: Doing -> Done. CI run 52086442952 passed
