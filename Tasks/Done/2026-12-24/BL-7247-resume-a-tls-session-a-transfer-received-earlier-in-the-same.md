---
id: BL-7247
title: Resume a TLS session a transfer received earlier in the same run
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary/SocketCallbackConnector.cs, Conformance/UnitProgram/Curl.Conformance.UnitProgram.UnitLibrary/Dns/Tls/Unit3304TlsSessionPeerKey.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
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

- [x] Two URLs of one server in one run, each on its own connection, resume and send early data on the second as curl 8.24.0 does, measured with `%{tls_earlydata}`.
- [x] `--no-sessionid` still offers no session, and the `--ssl-sessions` file is written as before.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the cache's `Track` kept a reader of each connection's tickets, read only when the file was written. Each ticket now goes in as it arrives
  (`TlsSessionCache.Add`). ADR-1877 records the key, which now names the URL's scheme, host and port, every proxy on the way and the TLS versions.
- Measured 2026-12-23 on Linux, curl 8.24.0 against Curl built from this change, nginx 1.31.11, 28 cases (`--tls-earlydata -v`). Same answer in 24:
  same server, three URLs, a name again after another, `--cert` both times, one proxy twice, `--connect-to` while verifying, `--no-alpn` second and
  `-Z --parallel-max 1` resume; another port, name, trust setting, client certificate, ciphers, curves or versions, `--no-sessionid`,
  `--connect-to` under `-k` and `-Z` with all at once do not. The early data differs by 7 bytes, the length of that curl build's longer `User-Agent`.
- The four that differ: a proxy after a direct connection, and another proxy (deliberate, ADR-1877), and TLS 1.2 twice (BL-7291).
- Two sessions per peer: six URLs with early data give full, resumed, resumed, full, resumed, resumed in both, as nginx sends two tickets on a full
  handshake and none after early data.
- `--ssl-sessions`: a second run still resumes, and the file keeps its format; that curl build has no `--ssl-sessions`, so it was compared with Curl before
  the change. Lines an older Curl wrote (`IMPL-Curl/2`) stay in the file and are no longer offered.
- `SslStream` transfers on Linux made a full handshake each time before and still do (BL-7290), in the same 28 cases without `-v`; only `--cert` twice, which runs on the hand-built client, now resumes. BL-7274 then moved them to that client, so they resume too. On Windows nothing was measured against a server; the
  partition's answers are unit tested.
- `-v` of a resumed connection lacks curl's certificate lines (BL-7292). HTTPS proxy sessions: BL-7289.
- The new tests were seen to fail with the key's new parts taken out (11 failures) and with tickets not kept (18).
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 92366e5b 8a2fd83d 47f88e4b c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51552329735 passed
