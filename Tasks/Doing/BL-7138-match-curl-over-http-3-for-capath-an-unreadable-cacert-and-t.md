---
id: BL-7138
title: Match curl over HTTP/3 for --capath, an unreadable --cacert and the trust lines of -v
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7138 — Match curl over HTTP/3 for --capath, an unreadable --cacert and the trust lines of -v

## Goal

Over HTTP/3 the trust options and their messages match curl 8.24.0.

## Context

Found in BL-7129, measured on 2026-12-23 with the published Curl and curl 8.24.0.

- Windows, `--http3-only --capath <hashed folder>` alone: curl accepts the server certificate (exit 0), Curl refuses it (exit 60).
- Windows, `--cacert` naming a file that holds no certificate: both exit 77. curl's text is `Failed to connect to <host>:<port> after N ms:
  Problem with the SSL CA cert (path? access rights?)`, Curl's `error adding trust anchors from file: <file>`.
- Linux, `-v`: curl prints `  CApath: /etc/ssl/certs` after the `CAfile` line, Curl does not.
- Windows, `-v`: curl prints `OpenSSL verify result: 0` before `SSL certificate verified via OpenSSL.`, Curl does not.

## Acceptance criteria

- [ ] Each of the four differences is closed and pinned by a unit test, or an ADR says why not.
- [ ] No certificate curl 8.24.0 refuses becomes accepted.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 30a59e69 f13a31c5 c271975f.
