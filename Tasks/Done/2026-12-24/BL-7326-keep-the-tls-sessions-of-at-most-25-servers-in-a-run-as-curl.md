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
completed: 2026-12-24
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

- [x] The five rows above give curl's answer, for TLS 1.2 and for TLS 1.3 sessions.
- [x] `HandBuiltTlsProvider` does not keep the finished stream of every server a long run visits, and an FTP data connection still resumes its control connection's session.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: `TlsSessionCache` had no limit on servers and `HandBuiltTlsProvider` remembered the last handshake with every one. The cache now holds 25 (`MaximumPeers`) and places a
  new server by curl's rule; `TlsSessionSources` drops the oldest handshakes whose connection has closed once it holds more than 25, never one whose connection is open. ADR-1927.
- Measured on 2026-12-24 on Linux, 30 `openssl s_server -www` ports in one container: 12 orders of servers over TLS 1.2 and over TLS 1.3, first by session lane 3, again by lane 1.
  The built Curl gives curl 8.24.0's `New` or `Reused` in all 24, and the same number of resumed visits in each. The table is in ADR-1927.
- Not measured: the limit of a libcurl share and of the `--ssl-sessions` file (read by lane 3 in curl's source; that curl build has no `--ssl-sessions`), and anything on Windows
  against a server. That an FTP data connection still resumes its control connection's session is pinned by unit tests, not run against an FTPS server for this change.
- Tests: Networking 7437 passed on Windows and 7400 on Linux, `Curl.Conformance.UnitTests` 4713, `Curl.Console.UnitTests` 4016, none failed. Gates on the coverage of those three
  projects: every changed member passes; the three members of the library reported (`DohDnsResolver`, `TcpConnector.DialerFor`, `CloseIdleToMakeRoomAsync`) were not changed here.
- The first run of the Networking tests had one failure, gone in the next: `ConnectAsync_AConnectThatFails_TakesItsNumberBeforeItWakesTheWaitingTransfer`,
  `Assert.IsTrue(isNumbered)`, actual false. It is BL-7349, fixed since.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: e5897ac3 9130fe72 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51678646789 passed
