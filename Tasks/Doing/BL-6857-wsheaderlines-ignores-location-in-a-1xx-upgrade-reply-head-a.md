---
id: BL-6857
title: WsHeaderLines ignores Location in a 1xx upgrade reply head, as curl 8.24.0 reads Location only from status 200 up
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsHeaderLines.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6857 — WsHeaderLines ignores Location in a 1xx upgrade reply head, as curl 8.24.0 reads Location only from status 200 up

## Goal

WsHeaderLines.CheckLocation ignores a Location line in a head whose status is below 200 (a 101 upgrade reply included), as curl 8.24.0 lib/http.c http_header_l does (`k->httpcode/100 >= 2`), and still refuses two different Location values from 200 up.

## Context

- Found while closing GF-0140 (BL-6839), which made HttpResponseHeadBuilder in the Http library ignore Location in 1xx heads. WsHeaderLines is the WebSocket library's own copy of that check and says every head is checked, a 101 included.
- WsHeaderLines.FindRefusedLine takes the head bytes, status line to blank line: read the status code from its first line.

## Acceptance criteria

- [ ] A 101 upgrade reply head with two different Location lines is not refused, as curl 8.24.0.
- [ ] A head with status 200 or above with two different Location lines is still refused with Multiple Location headers (exit 8).
- [ ] `dotnet build -warnaserror` is clean and the fast tests are green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 4e263480 c165f762 7ac22caa.
