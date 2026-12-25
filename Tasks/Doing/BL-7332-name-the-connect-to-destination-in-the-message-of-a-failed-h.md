---
id: BL-7332
title: Name the --connect-to destination in the message of a failed HTTP/3 connect
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7332 — Name the --connect-to destination in the message of a failed HTTP/3 connect

## Goal

With `--connect-to`, a failed HTTP/3 connect says `via <host>:<port>` as curl does.

## Context

Measured by session lane 4 on 2026-12-24 on Windows with curl 8.24.0, `--http3-only --connect-to ::127.0.0.1:` and a server certificate the CA file does not sign. curl: `curl: (60) Failed to connect to srv:4415 via 127.0.0.1:4415 after 5 ms: SSL peer certificate or SSH remote key was not OK`. Curl leaves out `via 127.0.0.1:4415`. curl on Linux (OpenSSL 4.1.1) names it too. Over TCP a refused connect names it in both.

## Acceptance criteria

- [ ] A unit test pins the text for a refused server certificate and for a failed QUIC connect, with and without `--connect-to`.
- [ ] The built Curl prints curl's text for the measured command.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 89aa3070 36657516 c271975f.
