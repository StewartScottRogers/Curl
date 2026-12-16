---
id: BL-6803
title: IMAP fails a custom FETCH holding several literals with exit 8, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSession.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6803 — IMAP fails a custom FETCH holding several literals with exit 8, as curl 8.24.0

## Goal

A custom IMAP FETCH answered with more than one literal fails with `curl: (8) Multiple literals in FETCH response, only the first can be downloaded`, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `imap: fail on multiple literals in custom FETCH response [121]`. Measured 2026-12-16 (`-X "FETCH 1 (BODY[1] BODY[2])" imap://.../INBOX/;MAILINDEX=1`, server answer `* 1 FETCH (BODY[1] {3}` CRLF `abc BODY[2] {3}` CRLF `def)`): both write `* 1 FETCH (BODY[1] {3}` CRLF `abc` to stdout; curl 8.24.0 then prints the message and exits 8, Curl exits 0 with no message. Start in `ImapSession.cs`.

## Acceptance criteria

- [ ] The exchange above exits 8 with that message and the same stdout.
- [ ] A focused unit test in Curl.Original.Protocol.Imap.UnitTests pins it.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: e6fe11fb bc568536 5f6ca825.
