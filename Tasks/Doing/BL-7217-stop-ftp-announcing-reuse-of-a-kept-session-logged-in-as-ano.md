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
completed:
---
# BL-7217 — Stop FTP announcing reuse of a kept session logged in as another user

## Goal

A second FTP URL with other credentials writes no `* Reusing existing` line, as curl 8.24.0 writes none.

## Context

Found while fixing BL-7058 (mail). Read in the code, not measured: `FtpProtocolHandler` sets `PoolScheme` but not `ConnectTarget.AcceptsKeptSession`, so the pool may announce reuse of a kept session the handler then closes. Measure curl 8.24.0 first.

## Acceptance criteria

- [ ] A focused unit test in the FTP `.UnitTests` project pins that the connect target refuses a kept session of another login.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 1f9ec9cc.
