---
id: BL-7435
title: Read the response while --limit-rate holds an HTTP/1.1 upload back
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7435 — Read the response while --limit-rate holds an HTTP/1.1 upload back

## Goal

Curl reads what the server answers while `--limit-rate` holds an HTTP/1.1 upload back, and stops the upload at a refusal, as curl 8.24.0 does.

## Context

Found by session lane 3 on 2026-12-27 during BL-7412. Measured on Windows with curl 8.24.0 and Curl (native build), `-sSv -HExpect: --limit-rate 2000 --data-binary @<12000 bytes>`, against a loopback HTTP/1.1 server that reads 1000 bytes of the
body, answers after 1.3 s and then reads on:

- a 413 that keeps the connection: curl writes `HTTP error before end of send, stop sending`, stops (the server gets 4000 bytes) and closes the connection. Curl sends all 12000 bytes before it reads the 413. Both exit 0.
- a 401 answered with `--anyauth`: curl writes `close instead of sending 8000 more bytes` and goes on with a new connection. Curl sends the whole body first and resends on the same connection.

An upload at a limited rate can so go on long after it was refused. Curl reads the response only once a write is held up (ADR-1928), and the wait that keeps the rate (`HttpRequestBodyWriter.WriteBytesAtRateAsync`, and the one for a stream) is none.
`HttpEarlyResponseConnection.AwaitResponseWhileHeldAsync` could wait for the delay as it does for a write.

## Acceptance criteria

- [x] In the two cases above, with `--data-binary` and with `-T`, Curl stops where curl does, with its `-v` lines, measured against curl 8.24.0 on Windows and Linux; a 200 lets the upload go on.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27. Measured over HTTP/1.1 with curl 8.24.0 and Curl on Windows and Linux: 26 cases at `--limit-rate`, 12000 bytes at 2000 a second and 3000 at 1000, the server answering after 1000 bytes and 1.3 s and reading on.
  - curl stops at a 413 and at a 401 it answers with a second request (the server gets 4000 of 12000 bytes), also with `-T`, `-F`, `-T -`, a chunked body and after an `Expect` wait that ran out. A 200 is delivered at once and the body goes on; one with
    `Connection: close` ends the upload. A connection the server closes ends it with exit 52, one it resets with exit 56, on both platforms.
  - Before: `--data-binary` was sent whole each time, and `-T` too after an `Expect` wait. `-T` without one already stopped at a refusal, but a 200 was delivered only once the source gave more.
- Now all 26 cases agree in output, exit code and `-v` lines, except that a 413 with `Connection: close` has other `-v` lines, at full speed too (BL-7439). No delay or polling was added: the wait for the rate, on the injected `TimeProvider`, is raced against the
  one read of the connection.
- Off Windows a reset counted as the connection's end (exit 52) whenever the response was read during the upload. That is right only while a write is held up; during the wait for the rate or for the source it is exit 56, as curl's.
- Changed by this: a 401 answered with a second request while fewer than 2000 bytes are left now closes the connection at `--limit-rate`, as it does for a write held up, where curl sends the rest. BL-7438 put that right.
- The same change delivers an answer while `-T .` waits for its source, which BL-7433 asks for (its Notes). With `-T -`, whose read blocks curl, a closing 200 is now written before curl writes it; output and exit code are the same.
- Full run on 2026-12-27, for BL-7436 too: Http 3684 tests and the nine consumer suites passed, format clean, Http at 100% lines and branches with no failing member. The 26 cases were repeated with the native build on Windows.
- HTTP/2 and HTTP/3 have the same fault: BL-7441, after BL-7428.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2377a7c4 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52100096410 passed
