---
id: BL-7433
title: Read the response while -T . waits for its source after the wait for 100 Continue on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestBodyWriter.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7433 — Read the response while -T . waits for its source after the wait for 100 Continue on Windows

## Goal

While `-T .` waits for its source on Windows, Curl delivers what the server answers, also after the wait for `100 Continue` has run out and also when the answer is a 200, as curl 8.24.0 does.

## Context

Left over from BL-7418. Measured by session lane 3 on 2026-12-27 with `-T .` on Windows, whose source gives two bytes at once and the rest after 4 s, against a cleartext HTTP/1.1 server on the same computer that answers after 1.5 s and stays
open. curl writes the answer when it arrives, Curl once the source gives more. The output and the exit code are the same in the end.

- `Expect: 100-continue`, whose wait has run out by then: a `100`, a 413 and a closing 200.
- `Expect:`: a closing 200. A `100` and a 413 are already written at once.

On Linux, and with `-T -` on both, curl blocks in the read of standard input and writes the answer after it, so nothing differs there. `HttpRequestBodyWriter.ResponseRacedAgainstReads` leaves out every read after a wait for `100 Continue`, and
`RaceResponseAsync` waits for the read alone once a status below 300 has arrived (ADR-1928).

## Acceptance criteria

- [ ] In the four cases of the Context that differ, Curl writes the answer when it arrives, measured against curl 8.24.0 on Windows; Linux and `-T -` stay as they are.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27, after BL-7435, which changed both places the Context names. Measured again on Windows with `-T .`: the four cases, and a 200 that keeps its connection, are now written when they arrive, as curl does. Left are `-v` lines only: with a closing 200
  Curl lacks `we are done reading and this is set to close, stop send` and counts what the source gave later (`abort upload after having sent 14 bytes` for curl's 7); after the wait it lacks `Done waiting for 100-continue` and, for an answer that stops
  the upload, the count in `abort upload`; a closing 413 is BL-7439. Not measured on Linux.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: c1df648a 40307d67 c271975f.
