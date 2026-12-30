---
id: BL-7643
title: End with the send failure when a server resets an HTTPS upload mid-body, as curl's Schannel build does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/MissingCloseNotifyException.cs, Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7643 — End with the send failure when a server resets an HTTPS upload mid-body, as curl's Schannel build does

## Goal

With a server that resets an HTTPS upload part way and sends no response, Curl ends with exit 55 as curl does.

## Context

Measured in BL-7638 on Windows with curl 8.24.0 (Schannel), `Record-CurlExchange.ps1 -Tls -RespondAfterBodyBytes 100000 -ResetWithoutDraining` with an empty response and `-k -T` of 8 MB, 10 runs, with and without a client certificate request: curl exit 55 `Send failure: Connection was reset`; Curl exit 56 `Recv failure: Connection was reset` (aborted without `--cert`), because the pending read meets the reset before a write fails. ADR-1558's BL-7638 addition has the table. Linux was not measured.

## Acceptance criteria

- [x] The case is measured again with curl 8.24.0, and Curl gives curl's answer in most of at least 20 runs, or an ADR names why it cannot.
- [x] A unit test pins the rule.

## Notes

Commit: `fix(http,tls): BL-7643 ...`. Cause: Curl's pending read of the response met the reset before a write failed, so the
response's reader reported exit 56. curl's Schannel build meets it in its write. ADR-1558's BL-7643 addition has the rule and the
measurements (no new ADR; 2044 unused). Measured on Windows with System32 curl 8.23.0 (Schannel): exit 55 whenever a body byte was
being sent, also with the server stopped reading; exit 56 after the head alone during the `100 Continue` wait. The official curl 8.24.0
(LibreSSL, no Schannel backend) gives 56, 20 of 20, so off Windows Curl keeps 56. Curl now: 55 in 20 of 20 without a certificate, 20
of 20 with one requested, 8 of 8 with `--cert`; a `413` before the reset is still delivered. Linux was not measured on a Linux host.
The `--cert` rows of ADR-1558's BL-7638 table named "curl 8.24.0" for Schannel; which build that was is not known here.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: e603900c c66c3dd9.
- 2026-12-30: Doing -> Done. CI run 52816011621 passed
