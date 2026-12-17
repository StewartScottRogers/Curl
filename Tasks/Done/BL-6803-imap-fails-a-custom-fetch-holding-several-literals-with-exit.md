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
completed: 2026-12-16
---
# BL-6803 — IMAP fails a custom FETCH holding several literals with exit 8, as curl 8.24.0

## Goal

A custom IMAP FETCH answered with more than one literal fails with `curl: (8) Multiple literals in FETCH response, only the first can be downloaded`, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `imap: fail on multiple literals in custom FETCH response [121]`. Measured 2026-12-16 (`-X "FETCH 1 (BODY[1] BODY[2])" imap://.../INBOX/;MAILINDEX=1`, server answer `* 1 FETCH (BODY[1] {3}` CRLF `abc BODY[2] {3}` CRLF `def)`): both write `* 1 FETCH (BODY[1] {3}` CRLF `abc` to stdout; curl 8.24.0 then prints the message and exits 8, Curl exits 0 with no message. Start in `ImapSession.cs`.

## Acceptance criteria

- [x] The exchange above exits 8 with that message and the same stdout.
- [x] A focused unit test in Curl.Original.Protocol.Imap.UnitTests pins it.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

No curl 8.24.0 binary was installed (the Git for Windows build here is 8.22.0, others 8.17 to 8.23), so the change follows lib/imap.c at curl-8_24_0 and the BL-6785 measurement above. Two checks, both in Curl.Original.Protocol.Imap.UnitLibrary: (1) after a listing's literal is copied, bytes already read that hold a `{` outside quotes (imap_find_literal) end it with exit 8 and the message, after LOGOUT; (2) the final FETCH state: a plain FETCH's completion read, and a custom -X command whose literal did not arrive whole with its line (curl then sets maxdownload, so imap_done waits for the completion), fail on a non-tagged, non-untagged line holding a literal marker. A custom command whose literal came whole sets no download, so a later read is not looked at: the existing measured test (")" and the completion are never read) still holds. Doubt: LOGOUT after the failure is inferred from the -I-refusal and completion-not-OK paths, not measured.
## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: e6fe11fb bc568536 5f6ca825.
- 2026-12-16: Doing -> Done. Exit 8 with the message when a FETCH response holds a second literal; gates measured from Curl.Original.Protocol.Imap.UnitTests only
