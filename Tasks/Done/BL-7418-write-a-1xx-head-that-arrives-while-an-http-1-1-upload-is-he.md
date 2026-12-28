---
id: BL-7418
title: Write a 1xx head that arrives while an HTTP/1.1 upload is held up
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.RequestBodySending.cs]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7418 — Write a 1xx head that arrives while an HTTP/1.1 upload is held up

## Goal

Curl writes a 1xx head that arrives while an HTTP/1.1 upload is held up at once, as curl 8.24.0 does.

## Context

Left over from BL-7383, which does so for HTTP/2 and for every request whose body has gone out. Measured by session lane 3 on 2026-12-26 on Windows and Linux with `-sSiN -m 7 --http1.1 -T <64 MB file>` against a cleartext server on
the same computer that reads the head, sends `100 Continue` and then neither reads nor sends:

- `-H Expect:`, the 100 at once or after 1.5 s: curl writes `HTTP/1.1 100 Continue` when it arrives. Curl writes nothing, not even when `-m` ends it (28 for both).
- `-H "Expect: 100-continue"`, the 100 after 1.5 s, when the wait has run out: the same.

The response is read beside the upload by `HttpEarlyResponseConnection` (ADR-1928), which keeps the bytes until the body is sent.

## Acceptance criteria

- [x] In the three cases above, and with `-T -` from a slow source, Curl writes the 100's head when it arrives, measured against curl 8.24.0 on Windows and Linux.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27. A 1xx head that arrives while a write is held up, or while a source read that is raced against the response is pending, is written at once
  (`HttpEarlyResponseConnection.AwaitResponseWhileHeldAsync`; ADR-1928 amended). Measured with curl 8.24.0 and Curl on Windows (native build) and Linux, `-T <64 MB>`, with and without
  `Expect: 100-continue`, the header file looked at while the transfer still ran and at its end: `100` at once; `100` after 1.5 s; `100` then a 413; `103`, `100`, 413; `100` then a closing
  200. All twelve rows are the same as curl's on both systems.
- `-T -` from a slow source: curl does not write the 100 when it arrives. It blocks in the read of standard input and writes it once the source gives more, on both systems. Curl writes it
  then too, or earlier, so there is nothing to match. curl does write it at once with `-T .` on Windows: Curl now does as well without `Expect`; after a wait for the 100 that ran out it does not (BL-7433).
- Found on the way and fixed here: a `100 Continue` and a 413 in one segment made Curl wait until `-m` (28), where curl delivers the 413 (0). The reader of the 100 had taken the 413's bytes.
- Full run on 2026-12-27: Http 3652 tests and the nine consumer suites passed, format clean, Http at 100% lines and branches with no failing member.

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 82579316 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52086442952 passed
