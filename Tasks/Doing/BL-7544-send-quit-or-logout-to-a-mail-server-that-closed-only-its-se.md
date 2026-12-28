---
id: BL-7544
title: Send QUIT or LOGOUT to a mail server that closed only its sending side
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitTests, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests]
requirement: none
created: 2026-12-28
completed:
---
# BL-7544 — Send QUIT or LOGOUT to a mail server that closed only its sending side

## Goal

After a mail server closes its sending side, Curl sends the goodbye curl 8.24.0 sends.

## Context

Found by BL-7210. With a mock that half-closes at MAIL, RCPT or end-of-data (SMTP), or after an APPEND (IMAP), curl 8.24.0 on Windows and Linux still sends `QUIT` or `LOGOUT`; Curl sends nothing. Exit codes and output already match. `SmtpSession.cs` states that a server that closes gets none.

## Acceptance criteria

- [ ] In each case above the server receives the same commands from Curl as from curl 8.24.0, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d564fb6d c271975f.
