---
id: BL-6111
title: Fix fitness finding STD-238: a TLS handshake that times out or fails inside an HTTP-proxy CONNECT tunnel misreports %{http_code}, %{http_connect} and %{num_connects}
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Curl.Networking.UnitLibrary/TcpConnector.ProxyConnect.cs, Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6111 — Fix fitness finding STD-238: a TLS handshake that times out or fails inside an HTTP-proxy CONNECT tunnel misreports %{http_code}, %{http_connect} and %{num_connects}

## Goal

STD-238 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: a TLS handshake that times out or fails inside an HTTP-proxy CONNECT tunnel misreports %{http_code}, %{http_connect} and %{num_connects}. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs for https/wss, 1 for the others; Linux 1) · **Area:** write-out over a CONNECT tunnel, https, wss, imaps, ftps, pop3s, smtps, ldaps, mqtts. Both platforms. Next to the STD-231 fix.
- **Mock servers:** a no-auth HTTP proxy on `127.0.0.1:23010` that forwards CONNECT; a listener on `127.0.0.1:23990` that accepts TCP and never answers; a listener on `127.0.0.1:23992` that reads 10 bytes, sends garbage and closes.
- **Repro:**
  - `curl -s -m 2 -o /dev/null -w "[%{exitcode} hc=%{http_code} cn=%{http_connect} nc=%{num_connects}]\n" -x http://127.0.0.1:23010 https://127.0.0.1:23990/`
  - the same with `-p` and `imaps://127.0.0.1:23990/` (also `wss`, `ftps`, `pop3s`, `smtps`, `ldaps`, `mqtts`)
  - TLS failure: `-m 3 … -x http://127.0.0.1:23010 https://127.0.0.1:23992/`
- **Expected (REF 8.22 and REF2 8.18):** timeouts `[28 hc=000 cn=200 nc=1]` for every protocol; TLS failures `[35 hc=000 cn=200 nc=1]`.
- **Actual (.NET):** `-m` timeout https `[28 hc=200 cn=000 nc=1]`; other protocols `[28 hc=200 cn=000 nc=0]`; TLS failure https `[35 hc=000 cn=000 nc=1]`, imaps `[35 hc=000 cn=000 nc=0]`; `--connect-timeout` https `[28 hc=000 cn=000 nc=1]`. Exit codes and stderr match.
- **Likely location:** the CONNECT status is lost or misfiled when the TLS step after the tunnel fails: `Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs` (~line 221), `TcpConnector.ProxyConnect.cs:33`, `Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs`; for https `HttpProtocolHandler.Connecting.cs` `FailedConnectReport`; the IMAP/FTP/WS/LDAP/MQTT/POP3/SMTP handlers read `ProxyConnectResponseCode` themselves and do not count the connection.
- **Acceptance check:** `curl -s -m 2 -o /dev/null -w "[%{exitcode} hc=%{http_code} cn=%{http_connect} nc=%{num_connects}]\n" -p -x http://127.0.0.1:23010 imaps://127.0.0.1:23990/` prints `[28 hc=000 cn=200 nc=1]`, and the TLS-failure https command prints `[35 hc=000 cn=200 nc=1]`, on Windows and Linux.

## Acceptance criteria

- [ ] `curl -s -m 2 -o /dev/null -w "[%{exitcode} hc=%{http_code} cn=%{http_connect} nc=%{num_connects}]\n" -p -x http://127.0.0.1:23010 imaps://127.0.0.1:23990/` prints `[28 hc=000 cn=200 nc=1]`, and the TLS-failure https command prints `[35 hc=000 cn=200 nc=1]`, on Windows and Linux.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 4aa0d005 69116afe 3d836d5e.
