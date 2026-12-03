---
id: BL-6220
title: Fix fitness finding STD-260: a CONNECT reply with a header line that has no colon: curl keeps the tunnel for non-HTTP schemes, the port fails every scheme and loses the CONNECT status
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/HttpProxyTunnelReply.cs, Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Curl.Networking.UnitTests/HttpProxyTunnelReplyNoColonHeaderTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6220 — Fix fitness finding STD-260: a CONNECT reply with a header line that has no colon: curl keeps the tunnel for non-HTTP schemes, the port fails every scheme and loses the CONNECT status

## Goal

STD-260 from the outside fitness review of 2026-12-02T1448 no longer reproduces: a CONNECT reply with a header line that has no colon: curl keeps the tunnel for non-HTTP schemes, the port fails every scheme and loses the CONNECT status. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP proxy CONNECT, both platforms.
- **Mock proxy:** on `127.0.0.1:43995`: reads the request head, sends `HTTP/1.1 200 OK\r\nbad header\r\n\r\n`, and keeps the connection open.
- **Repro:**
  - `curl -sS -m 4 -o /dev/null -w "[%{exitcode} cn=%{http_connect} hs=%{size_header} nc=%{num_connects}]\n" -p -x http://127.0.0.1:43995 ftp://127.0.0.1:43080/x`
  - the same with `http://127.0.0.1:43080/x`
- **Expected (REF1 8.22 and REF2 8.18):** ftp (also imap, dict): `[28 cn=200 hs=31 nc=1]` (the tunnel is kept and the transfer times out); http: `curl: (43) Invalid response header`, `[43 cn=200 hs=17 nc=1]`.
- **Actual (.NET):** every scheme `curl: (43) …`, `[43 cn=000 hs=0 nc=1]`; on Linux non-HTTP schemes show `nc=0`.
- **Likely location:** `Curl.Networking.UnitLibrary/HttpProxyTunnelReply.cs` / `TcpConnector.HttpProxyTunnel.cs`.
- **Acceptance check:** the ftp command prints `[28 cn=200 hs=31 nc=1]`; the http command prints `[43 cn=200 hs=17 nc=1]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the ftp command prints `[28 cn=200 hs=31 nc=1]`; the http command prints `[43 cn=200 hs=17 nc=1]`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/HttpProxyTunnelReplyNoColonHeaderTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 2dbddda7 bd6c84ce 06ae493a efc6e1b7.
