---
id: BL-7247
title: Resume a TLS session a transfer received earlier in the same run
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionCache.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7247 — Resume a TLS session a transfer received earlier in the same run

## Goal

A second connection to the same server in one run offers the TLS session the first one received, as curl 8.24.0 does.

## Context

Measured by session lane 3 on 2026-12-23 while working on BL-7169, on Linux against nginx 1.30.8 (TLS 1.3, `ssl_early_data on`, tickets on):
`curl -q -sS --cacert root.pem --tls-earlydata -H "Connection: close" -w ' %{http_code} early=%{tls_earlydata};' URL URL`.
curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`) resumes on the second URL and sends early data (`early=104`, nginx logs the session reused) in 20 of 20 runs.
Curl does a full handshake for both (`early=0`, 20 of 20). With `--ssl-sessions FILE` and two runs it does resume.

Read in the code: `TlsSessionCache.Track` keeps a reader of each connection's received sessions, and only `ListSessions`, which writes the file, reads them.
`Take`, which a new connection calls, looks at the sessions loaded from the file alone. ADR-0319 does not decide this. The same cache serves Libcurl's shared SSL sessions.
Not measured: transfers `SslStream` carries, `--no-sessionid`, `-Z`, and what the two sessions per peer limit does here.

## Acceptance criteria

- [ ] Two URLs of one server in one run, each on its own connection, resume and send early data on the second as curl 8.24.0 does, measured with `%{tls_earlydata}`.
- [ ] `--no-sessionid` still offers no session, and the `--ssl-sessions` file is written as before.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 92366e5b 8a2fd83d 47f88e4b c271975f efc6e1b7.
