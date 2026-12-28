---
id: BL-7214
title: Measure where curl 8.24.0 writes Established connection for IMAP, SMTP and POP3
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Imap, Original/Protocols/Smtp, Original/Protocols/Pop3]
requirement: none
created: 2026-12-23
completed: 2026-12-28
---
# BL-7214 — Measure where curl 8.24.0 writes Established connection for IMAP, SMTP and POP3

## Goal

`IMAP`, `SMTP` and `POP3` write the `Established connection` line where curl 8.24.0 does.

## Context

ADR-1766 (BL-7052): curl 8.24.0 writes FTP's line after the login and never for a refused one, so
`ConnectionOpenedEvent.IsInfoLineHeld` was added and only FTP sets it. The mail protocols have a login phase too and
still write the line at TCP connect. Where curl writes theirs was not measured.

## Acceptance criteria

- [x] curl 8.24.0 was measured for each of the three, for a successful and a refused login, and the result is in Notes.
- [x] Curl writes the line where curl does, pinned by a unit test per corrected protocol, or Notes say it already does.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

No code change: Curl already writes the line where curl does. Measured 2026-12-28 with curl 8.24.0 on Windows and Linux against
`Record-CurlExchange.ps1 -Imap`, `-Pop3` and `-Smtp` on this computer, `-v -u u:p`, login accepted (exit 0) and refused (exit 67):
in all twelve runs `* Established connection to ...` follows `*   Trying ...` directly, before the protocol's greeting exchange, and
is written for a refused login too. FTP alone holds it until after the login (ADR-1766). Curl on Windows gave the same lines.

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e4531ab7 8d16e491 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. Measured: Curl already writes the line where curl does; no code changed. CI run 52298016426 passed.
