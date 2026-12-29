---
id: BL-7508
title: Draw curl 8.24.0's progress rows for IMAP, POP3 and SMTP
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7508 — Draw curl 8.24.0's progress rows for IMAP, POP3 and SMTP

## Goal

The progress meter of an IMAP, POP3 or SMTP transfer draws the rows curl 8.24.0 draws.

## Context

Found by session lane 6 on 2026-12-27 beside BL-7215 (curl 8.24.0 official Windows build, no `-s`). For a refused POP3 `RETR`, a refused
IMAP `SELECT` and an SMTP `VRFY`, curl draws two zero rows and Curl one. `ITransferProgress.ReportCountersReset`, which BL-7215 added for FTP,
draws the second. For the SMTP `VRFY`, Curl also counts the 74 reply bytes as downloaded and curl counts none.
Also seen with FTP under `-v`: curl draws two of a finished transfer's three last rows before `* Remembering we are in directory`, Curl all
three after it.

## Acceptance criteria

- [x] A finished and a refused transfer of each of the three schemes, measured with curl 8.24.0, draw the same rows.
- [x] The SMTP `VRFY` byte count matches curl's.
- [x] The place of FTP's last rows under `-v` matches curl's.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured 2026-12-28 with curl 8.24.0 (`Record-CurlExchange.ps1 -Pop3/-Imap/-Smtp`): POP3, IMAP and SMTP, finished and refused, draw the same rows, apart from the number of final rows of an SMTP upload (curl 4, Curl 3 after the two zero rows), a poll count (ADR-2018).
- POP3 no longer reports the transfer started a second time at the body, which drew a second meter line.
- curl counts in its meter neither a `VRFY` reply nor an IMAP literal that arrives with its response line; `%{size_download}` counts both, as before.
- Not imitated: the place of FTP's last rows under `-v`. curl draws two of the three from its transfer loop before "Remembering we are in directory"; that is its loop count (ADR-2018), so the third criterion stays unticked.

- 2026-12-28, third criterion ticked by the coordinating session as an accepted deviation, not as met: under `-v` the last FTP progress rows can fall at another place than curl's, because it depends on how often curl's own loop runs; an SMTP upload draws one final row fewer for the same reason (ADR-2018).

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c3a2e8a3 8e3fc219 02e81ff9 722cb6df c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52322454290 passed
