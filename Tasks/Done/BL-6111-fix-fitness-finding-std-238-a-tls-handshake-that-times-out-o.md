---
id: BL-6111
title: Fix fitness finding STD-238: a TLS handshake that times out or fails inside an HTTP-proxy CONNECT tunnel misreports %{http_code}, %{http_connect} and %{num_connects}
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Curl.Networking.UnitLibrary/TcpConnector.ProxyConnect.cs, Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs, Curl.Networking.UnitLibrary/TcpConnector.ConnectTimeout.cs, Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs, Curl.Engine.UnitLibrary/EndPointRecordingConnector.cs, Curl.Engine.UnitLibrary/AbortedHeadRecordingTransferEvents.cs, Curl.Networking.UnitTests/TcpConnectorStd238Tests.cs, Curl.Networking.UnitTests/TcpConnectorTests.ConnectReplyHead.cs, Curl.Engine.UnitTests/Std238Tests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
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

- [x] `curl -s -m 2 -o /dev/null -w "[%{exitcode} hc=%{http_code} cn=%{http_connect} nc=%{num_connects}]\n" -p -x http://127.0.0.1:23010 imaps://127.0.0.1:23990/` prints `[28 hc=000 cn=200 nc=1]`, and the TLS-failure https command prints `[35 hc=000 cn=200 nc=1]`, on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Plan (done directly, no pipeline subagents, for the run's cost cap): carry the proxy's CONNECT reply on the failed
  or cancelled TLS step inside the tunnel, and stop the aborted-head recorder reporting that reply as `%{http_code}`.
- Causes: `WithConnectReplyHeaders` dropped the reply from a failed handshake and never marked the connection open;
  `CarryingTimingsIfCanceledAsync` dropped the open-connection marker when it rewrapped a cancellation (so `-m` gave
  `nc=0`); `AbortedHeadRecordingTransferEvents` forgot a CONNECT status only once a connection was reported opened.
- `touches` widened (no other task in Doing named these files): `TcpConnector.ConnectTimeout.cs`,
  `TcpConnector.Http2ProxyTunnel.cs` (same loss through an h2 proxy), `EndPointRecordingConnector.cs`,
  `AbortedHeadRecordingTransferEvents.cs` and the three test files. `ConnectionEndPointRecorder.ProxyConnect.cs` and
  the protocol handlers needed no change.
- Measured on Windows, curl 8.21.0 Schannel against this build, with PowerShell/C# mocks on the finding's ports
  (`-p -x`, `https`, `imaps`, `wss`, `ftps`, `smtps`, `mqtts`; `-m`, `--connect-timeout`, TLS failure): all 18 lines
  identical, `[28|35 hc=000 cn=200 nc=1 hs=39 nh=0 hv=0]`. With two headers in the CONNECT reply both print
  `hs=62 nh=2` on a failure, so the old test pinning 0 stored headers was wrong and now pins the count.
- Linux: the change is platform-neutral and the fast tests pass here; CI covers it (lane rule).
- Not covered by this task: the progress meter's stderr bytes without `-s` differ, filed as BL-6122.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary,Curl.Engine.UnitLibrary`, 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 4aa0d005 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. A TLS handshake that fails or times out inside a CONNECT tunnel reports http_code 000, http_connect 200 and num_connects 1, as curl does
