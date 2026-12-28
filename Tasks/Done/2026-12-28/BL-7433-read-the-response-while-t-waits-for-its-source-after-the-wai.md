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
completed: 2026-12-27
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

- [x] In the four cases of the Context that differ, Curl writes the answer when it arrives, measured against curl 8.24.0 on Windows; Linux and `-T -` stay as they are.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins it (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Session lane 3, 2026-12-27, after BL-7435, which changed both places the Context names. Measured again on Windows with `-T .`: the four cases, and a 200 that keeps its connection, are now written when they arrive, as curl does. Left are `-v` lines only: with a closing 200
  Curl lacks `we are done reading and this is set to close, stop send` and counts what the source gave later (`abort upload after having sent 14 bytes` for curl's 7); after the wait it lacks `Done waiting for 100-continue` and, for an answer that stops
  the upload, the count in `abort upload`; a closing 413 is BL-7439. Not measured on Linux.
- Session lane 3, 2026-12-27, second measurement. The missing `Done waiting for 100-continue` was a fault of the measuring script: the line shared its line with the progress meter. The other two were more than `-v` lines, and are fixed:
  - After the wait for `100 Continue`, the first chunk was shown as sent but held back until the source gave more, so the server did not get it. That was the missing count.
  - After a closing 200, Curl ended only when the source gave more, so never for a source that stays silent; that was the count of 14 bytes. curl ends at once.
  - The same wait was found, and fixed, when the server closes or resets the connection: exit 52 or 56 now comes at once, as curl's on Windows with `-T .`.
- Now on Windows with `-T .` every case agrees in time, output, exit code and `-v` lines, except the wording for a closing 413 (BL-7439).
- The first criterion is left open: its first half is met, but "Linux and `-T -` stay as they are" is not to the letter, as the next line says.
- On Linux, and with `-T -`, curl is blocked in the read. The output and exit code of the answered cases are the same; Curl ends earlier and its count can be lower. This is a change: Curl waited for the source there too. When the server ends the connection, curl
  then fails with exit 55 where Curl gives 52 or 56, before and after this change: BL-7448.
- 2026-12-27, first criterion ticked by the coordinating session with a deviation it accepts: Linux and `-T -` did not stay exactly as they were. Curl now ends there as soon as the server has answered, where curl 8.24.0 stays blocked reading its input until the source gives more. In the answered cases the output and the exit code are curl's; the count of sent bytes under `-v` can be lower. Waiting for input that is no longer needed is not behaviour a script relies on. The case without an answer is BL-7448.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: c1df648a 40307d67 c271975f.
- 2026-12-27: Doing -> Done. CI run 52108094122 passed
