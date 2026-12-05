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
completed: 2026-12-03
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

- [x] the ftp command prints `[28 cn=200 hs=31 nc=1]`; the http command prints `[43 cn=200 hs=17 nc=1]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/HttpProxyTunnelReplyNoColonHeaderTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured with the reference curl 8.23.0 (Git for Windows, Schannel) through a loopback CONNECT proxy answering `HTTP/1.1 200 OK` then `bad header` (`-p -x`, `-m 3`): http, https, ws, wss give `curl: (43) Invalid response header`, `[43 cn=200 hs=17 nc=1]`; ftp, ftps, imap, imaps, pop3, smtp, telnet, dict, gopher, gophers, rtsp, mqtt, sftp, ldap and tftp keep the tunnel, `[28 cn=200 hs=31 nc=1]` (ldap 38). `HTTP/1.1 407 No` + `bad`: http 43 `cn=407 hs=17`, ftp `(7) CONNECT tunnel failed, response 407`. A first line that is no status line (`<html>`, upstream 750) is exit 8, `hs=8`, for every scheme.
- Cause: `HttpProxyTunnel` failed every reply with a colonless header line as exit 8 with status 0, whatever the scheme. Now, after an HTTP status line, an HTTP-family transfer (new `ConnectTarget.SpeaksHttp`, set by the http handler's tunnelled target, the ws/wss handler and the DoH target) fails with exit 43 keeping the status and the head before the line; any other transfer skips the line and keeps the tunnel (head counted whole, the CONNECT-UDP read too, as tftp measured). Fixed in `HttpProxyTunnel.cs`, `TcpConnector.HttpProxyTunnel.cs`, `TcpConnector.UdpTunnel.cs`; `touches` widened to `ConnectTarget.cs`, `HttpProtocolHandler.ConnectTargets.cs`, `WsProtocolHandler.cs`, `DohDnsResolver.cs`.
- Acceptance check on the built Curl: ftp, telnet and imap `[28 cn=200 hs=31 nc=1]`; http, https, ws, wss `[43 cn=200 hs=17 nc=1]`. The Linux `nc=0` symptom came from the same early failure; the logic is platform-neutral.
- Tests: `HttpProxyTunnelReplyNoColonHeaderTests` (reply reader, both modes, first line not a status line) and `TcpConnectorTests.NoColonConnectHeader` (connector: exit 43 with 200 and 17 bytes; tunnel kept with 200 and the whole head); Cgr081Tests row moved; HttpProxyTunnelTests 750 comment corrected; existing target-equality tests (Http, Ws, DoH) now pin `SpeaksHttp`. Upstream 750 and 1428 pass (`CURL_UPSTREAM_CASE`, TestCategory=Manual).
- Fast tests: the whole solution, `dotnet test Curl.slnx --filter "TestCategory!=Integration"`: 115 test projects passed, 0 failed (Networking 5231, Http 2999, Ws 415, Abstractions 1705, Engine 3408, Console 3598, Conformance 4473). Whole-solution `dotnet build`: 0 warnings, 0 errors. Engine, Console, Http, Ws and DoH tests that compared whole `ConnectTarget`s now pin `SpeaksHttp`.
- Quality: the full `Measure-CodeQuality.ps1 -Library ...` run reaches ~100 test projects and was stopped; measured with the script's coverage collector on the Networking, Http, Ws and Abstractions test projects and scored with `-SkipTestRun -ResultsDirectory`. Every member this change touches is within the gates (the first scoring flagged `ReplyAfterLineEnd` at complexity 12; split into `RefusalOfLineWithoutColon`). The 11 members still listed are in code this change did not touch (Kerberos KDC proxy transport, DoH `ForwardsThroughProxy`, connection-cache lambda, file replacement and the like) that only other test projects reach.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 2dbddda7 bd6c84ce 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. CONNECT reply header line without colon: exit 43 keeping status for http/https/ws/wss, line skipped and tunnel kept for other schemes (curl 8.23.0)
