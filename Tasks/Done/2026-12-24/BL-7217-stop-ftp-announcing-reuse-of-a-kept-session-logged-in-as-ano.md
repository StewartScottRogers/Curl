---
id: BL-7217
title: Stop FTP announcing reuse of a kept session logged in as another user
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7217 — Stop FTP announcing reuse of a kept session logged in as another user

## Goal

A second FTP URL with other credentials writes no `* Reusing existing` line, as curl 8.24.0 writes none.

## Context

Found while fixing BL-7058 (mail). Read in the code, not measured: `FtpProtocolHandler` sets `PoolScheme` but not `ConnectTarget.AcceptsKeptSession`, so the pool may announce reuse of a kept session the handler then closes. Measure curl 8.24.0 first.

## Acceptance criteria

- [x] A focused unit test in the FTP `.UnitTests` project pins that the connect target refuses a kept session of another login.

## Notes

- 2026-12-24 (session lane 7): fixed on `work/dark-factory` in the `fix(ftp): BL-7217` commit. Only the message was
  wrong: the handler already closed a session of another login before using it, so no session was shared across users.
  Reproduced with the built curl, then measured curl 8.24.0 on the same server: the lines now match, and the first
  session is kept and reused by a third URL of its login.
- Seen, not fixed: the second control connection is numbered `#2` where curl says `#1`, before and after this fix.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 1f9ec9cc.
- 2026-12-24: Doing -> Done. CI run 51572743242 passed
