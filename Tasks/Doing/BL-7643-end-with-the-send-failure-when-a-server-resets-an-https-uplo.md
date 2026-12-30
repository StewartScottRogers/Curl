---
id: BL-7643
title: End with the send failure when a server resets an HTTPS upload mid-body, as curl's Schannel build does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-30
completed:
---
# BL-7643 — End with the send failure when a server resets an HTTPS upload mid-body, as curl's Schannel build does

## Goal

With a server that resets an HTTPS upload part way and sends no response, Curl ends with exit 55 as curl does.

## Context

Measured in BL-7638 on Windows with curl 8.24.0 (Schannel), `Record-CurlExchange.ps1 -Tls -RespondAfterBodyBytes 100000 -ResetWithoutDraining` with an empty response and `-k -T` of 8 MB, 10 runs, with and without a client certificate request: curl exit 55 `Send failure: Connection was reset`; Curl exit 56 `Recv failure: Connection was reset` (aborted without `--cert`), because the pending read meets the reset before a write fails. ADR-1558's BL-7638 addition has the table. Linux was not measured.

## Acceptance criteria

- [ ] The case is measured again with curl 8.24.0, and Curl gives curl's answer in most of at least 20 runs, or an ADR names why it cannot.
- [ ] A unit test pins the rule.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: e603900c c66c3dd9.
