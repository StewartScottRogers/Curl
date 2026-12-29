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
completed: 2026-12-28
---
# BL-7544 — Send QUIT or LOGOUT to a mail server that closed only its sending side

## Goal

After a mail server closes its sending side, Curl sends the goodbye curl 8.24.0 sends.

## Context

Found by BL-7210. With a mock that half-closes at MAIL, RCPT or end-of-data (SMTP), or after an APPEND (IMAP), curl 8.24.0 on Windows and Linux still sends `QUIT` or `LOGOUT`; Curl sends nothing. Exit codes and output already match. `SmtpSession.cs` states that a server that closes gets none.

## Acceptance criteria

- [x] In each case above the server receives the same commands from Curl as from curl 8.24.0, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured against curl 8.24.0 on Windows and Linux with a local mock that closes only its sending side, then again against the rebuilt Curl: the commands received, stderr and exit codes are equal in every case.

- curl says goodbye once authentication is over: SMTP at MAIL, RCPT, DATA, end of data, a partial end-of-data reply, a custom command and VRFY; POP3 at RETR, LIST, a custom command and a non-status line; IMAP at SELECT, FETCH, after the FETCH literal, APPEND, LIST, SEARCH and a custom command.
- It says nothing at the greeting, EHLO, CAPABILITY, CAPA, AUTH, AUTHENTICATE, or inside a FETCH literal. Curl already matched those.
- POP3 behaved the same way, so `Curl.Original.Protocol.Pop3` changed too, beyond `touches`.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: d564fb6d c271975f.
- 2026-12-28: Doing -> Done. CI run 52342448510 passed
