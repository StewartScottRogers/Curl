---
id: BL-7326
title: Keep the TLS sessions of at most 25 servers in a run, as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionCache.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7326 — Keep the TLS sessions of at most 25 servers in a run, as curl does

## Goal

A run keeps the TLS sessions of at most 25 servers and drops the least recently used server's first, as curl 8.24.0 does.

## Context

Measured on 2026-12-24 by session lane 6 on Linux: one command naming 30 loopback `openssl s_server -tls1_2 -www` ports, whose page says `New` or `Reused`;
curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`) and Curl at 7f86bdd64f.

| URLs in order | curl 8.24.0, last URL | Curl, last URL |
| --- | --- | --- |
| servers 1 to 25, then 1 | `Reused` | `Reused` |
| servers 1 to 26, then 1 | `New` | `Reused` |
| servers 1 to 26, then 2 | `Reused` | `Reused` |
| servers 1 to 25, 1, 26, then 1 | `Reused` | not measured |
| servers 1 to 25, 1, 26, then 2 | `New` | not measured |

`TlsSessionCache._peers` has no limit, so a long-lived program on `Curl.Api`, `Libcurl` or `Curl.Mcp` that visits many servers keeps two sessions, each with a ticket
of up to 64 KB, for every one of them. Read, not measured: `HandBuiltTlsProvider._sessionSources` also keeps the finished stream of the last
handshake with every server, for an FTP data connection to resume, and has no limit either. The limit of a libcurl share and of the `--ssl-sessions` file was not measured.

## Acceptance criteria

- [ ] The five rows above give curl's answer, for TLS 1.2 and for TLS 1.3 sessions.
- [ ] `HandBuiltTlsProvider` does not keep the finished stream of every server a long run visits, and an FTP data connection still resumes its control connection's session.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: e5897ac3 9130fe72 47f88e4b c271975f.
