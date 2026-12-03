---
id: BL-6223
title: Fix fitness finding STD-263: TFTP through an HTTP proxy (CONNECT-UDP): no -v lines, and the connect-failure message names the proxy's port instead of the target's
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpMasqueReply.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpMasqueProxyVerboseTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6223 — Fix fitness finding STD-263: TFTP through an HTTP proxy (CONNECT-UDP): no -v lines, and the connect-failure message names the proxy's port instead of the target's

## Goal

STD-263 from the outside fitness review of 2026-12-02T1448 no longer reproduces: TFTP through an HTTP proxy (CONNECT-UDP): no -v lines, and the connect-failure message names the proxy's port instead of the target's. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** TFTP via `-x http://`, both platforms.
- **Servers:** any TFTP server on `127.0.0.1:45069`; nothing listening on `127.0.0.1:45099`; a Python mock on `127.0.0.1:45098` that reads the request headers, answers `HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n` and closes.
- **Repro:**
  - `curl -sS -v -o /dev/null -x http://127.0.0.1:45099 tftp://127.0.0.1:45069/hello.txt`
  - `curl -sS -v -o /dev/null -x http://127.0.0.1:45098 tftp://127.0.0.1:45069/hello.txt`
  - `curl -sS -v -o /dev/null -x http://localhost:45099 tftp://127.0.0.1:45069/hello.txt`
- **Expected (REF1 8.22):**
  - Dead proxy: `* Trying 127.0.0.1:45099...`, `* connect to 127.0.0.1 port 45099 from  port 0 failed: Connection refused`, `* Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: …`, `* closing connection #0`, then `curl: (7) Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: Could not connect to server`. With `localhost`, also the resolve lines and both Trying attempts.
  - 403 proxy: 17 `-v` lines, including `* CONNECT-UDP: no ALPN negotiated`, `* Establishing HTTP proxy UDP tunnel to 127.0.0.1:45069`, the `> GET …/.well-known/masque/udp/127.0.0.1/45069/` request headers, `< HTTP/1.1 403 Forbidden` and `* CONNECT-UDP tunnel failed, response 403`.
- **Actual (.NET):** only the final stderr line. Dead proxy: `curl: (7) Failed to connect to 127.0.0.1:45099 over proxy 127.0.0.1 after 1 ms: …` (the proxy's port); with `localhost`: `…to localhost:45099 over proxy localhost…`. 403 proxy: only `curl: (7) CONNECT-UDP tunnel failed, response 403`. Exit codes and the bytes sent to the proxy match.
- **Likely location:** `Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs`, `FailThroughHttpProxyAsync` (~line 297): returns `connected.ErrorMessage` unchanged and passes no transfer events into the proxy connect, the request write or `TftpMasqueReply.ReadAsync`.
- **Acceptance check:** the three repros give REF's stderr apart from `ms` values; the first ends with `Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 …`; the second prints 17 lines.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the three repros give REF's stderr apart from `ms` values; the first ends with `Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 …`; the second prints 17 lines.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Tftp.UnitTests/TftpMasqueProxyVerboseTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reference: the machine's curl is 8.22.0 (Schannel, Debug build), not 8.23.0, so the lines are pinned from 8.22.0 as measured here with `Record-CurlExchange.ps1` (403, 200, 101 and a short reply) and a dead proxy; 8.23.0 could not be re-measured locally.
- Cause: `FailThroughHttpProxyAsync` passed no `Events` into the proxy connect and reported nothing around the CONNECT-UDP exchange; the connector named the proxy's own port in "Failed to connect to ... over proxy ..." and wrote a TCP-style "Established connection" and "from 0.0.0.0 port N".
- Fix: new `ConnectTarget.ConnectFailureDestination` (the server's host:port). For a forward-proxy target that sets it, `TcpConnector` names that destination in the failure, writes "connect to ... from  port 0 failed", and leaves the connection-opened event to the handler. The TFTP handler passes `Events`, sets the destination, and reports through new `TftpMasqueEvents`: ALPN line, "Establishing HTTP proxy UDP tunnel to", request and reply heads, "Ignoring Content-Length/Transfer-Encoding in CONNECT-UDP N response", tunnel-failed or tunnel-established lines, "Established connection", "set timeouts for state 0", "Proxy CONNECT aborted", and "closing connection #N".
- Measured on the built binary against a PowerShell loopback proxy: 403, 200 and dead-proxy (127.0.0.1 and localhost) -v output equals 8.22.0's apart from ms and the set-timeouts total. A `-v` through an HTTPS proxy is not measured (no local HTTPS proxy); it reports the connector's ALPN result.
- Tests: `TftpMasqueProxyVerboseTests` (7), `TcpConnectorTests.UdpTunnelDestination` (4), two `ConnectTargetTests`; existing target-equality assertions in `TftpHttpProxyTests` and `CurlCompositionProxyTests` now include the destination. Fast tests green: Tftp 318, Networking 5203, Protocol.Abstractions 1661, Console 3592, Engine 3360.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Tftp.UnitLibrary,Curl.Networking.UnitLibrary,Curl.Protocol.Abstractions.UnitLibrary` reports 0 failing members.
- Touches widened beyond the finding's list: Curl.Networking.UnitLibrary (TcpConnector.*, AddressFamilyRace), Curl.Protocol.Abstractions.UnitLibrary/ConnectTarget.cs, Curl.Console.UnitTests/CurlCompositionProxyTests.cs, Tftp CLAUDE.md.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e5bc1b63 a3dae680 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Fixed: TFTP through an HTTP proxy reports curl's -v lines and names the server in the connect failure; quality 0 failing
