---
id: BL-7291
title: Resume a TLS 1.2 session a transfer received earlier in the same run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionCache.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7291 — Resume a TLS 1.2 session a transfer received earlier in the same run

## Goal

A second connection to a TLS 1.2 server in one run offers the TLS 1.2 session the first one received, as curl 8.24.0 does.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
Two URLs of a TLS 1.2 only server, and two URLs under `--tls-max 1.2`: curl resumes on the second (nginx `reused=r`, `-v` `SSL reusing session`). Curl makes a full handshake both times.
`TlsSessionCache` holds TLS 1.3 records only (`TlsSessionCodec`, `Tls13ProtocolId`); the hand-built client resumes a `Tls12Session` only for an FTP data connection. curl puts a TLS 1.2 session back in its cache after it offers it, and one TLS 1.2 session replaces a peer's TLS 1.3 ones. The peer key of ADR-1877 applies as it is.

## Acceptance criteria

- [ ] Two URLs of a TLS 1.2 server in one run, on the hand-built client, resume on the second as curl 8.24.0 does, and a changed port, proxy, trust setting or client certificate makes a full handshake.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 213a8e8d 47f88e4b c271975f.
