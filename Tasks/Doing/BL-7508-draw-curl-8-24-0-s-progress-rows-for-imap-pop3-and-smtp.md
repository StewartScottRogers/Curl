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
completed:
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

- [ ] A finished and a refused transfer of each of the three schemes, measured with curl 8.24.0, draw the same rows.
- [ ] The SMTP `VRFY` byte count matches curl's.
- [ ] The place of FTP's last rows under `-v` matches curl's.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: c3a2e8a3 8e3fc219 02e81ff9 722cb6df c271975f efc6e1b7.
