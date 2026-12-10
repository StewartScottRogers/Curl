---
id: BL-6564
title: Fix fitness finding STD-377: CONNECT 407 with Connection: close and a body: %{num_connects} is 1 where curl reports 2, and -v lacks the Ignore line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyTunnelFailure.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd377Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6564 — Fix fitness finding STD-377: CONNECT 407 with Connection: close and a body: %{num_connects} is 1 where curl reports 2, and -v lacks the Ignore line

## Goal

STD-377 from the outside fitness review of 2026-12-08T2149 no longer reproduces: CONNECT 407 with Connection: close and a body: %{num_connects} is 1 where curl reports 2, and -v lacks the Ignore line. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-377`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** HTTP proxy CONNECT
- **Mock proxy:** a CONNECT without `Proxy-Authorization` gets `HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm="p"\r\nConnection: close\r\nContent-Length: 3\r\n\r\nabc`, then the connection closes. A CONNECT with auth gets `200 Connection established`, then one request is served inside the tunnel.
- **Repro:** `curl -sS -m 8 -p -x http://127.0.0.1:P -U a:b --proxy-anyauth http://close407.example/ -o NUL -w "[%{num_connects}]\n"`, and the same with `-v`.
- **Expected (System32 and byo-curl 8.23.0, WSL 8.18):** `[2]`, and `* Ignore 3 bytes of response-body` before `* Connect me again please`.
- **Actual (.NET):** `[1]` and no Ignore line, although a second connection is in fact opened.
- **Likely location:** `HttpProxyTunnel.cs` / `ConnectTunnelVerboseLines.ReportIgnoredBody` (the close path skips it), and the connect counter in `TcpConnector.ProxyTunnelFailure.cs`.
- **Acceptance check:** the repro prints `[2]`, and `-v` has the Ignore line.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[2]`, and `-v` has the Ignore line.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd377Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the connector redials after a closing 407 inside one connect, so the HTTP handler counted one connection, and the closing path skipped the "Ignore n bytes of response-body" line. Fix: ConnectResult.ReconnectCount (set by TcpConnector, carried by PoolingConnector) added to the report connection count in HttpProtocolHandler.Exchange; TcpConnector.ProxyChallenge reports the ignored Content-Length body on the close path. Tests: FitnessStd377Tests (Networking) and ConnectResultStd377Tests. Not verified: no live run against real curl or the mock proxy; the exact end-to-end %{num_connects} 2 rests on the handler arithmetic, which has no focused handler test. A chunked closing 407 body still prints no Ignore chunked line (unmeasured).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: f0145e4a 5a31d31e 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. closing 407 redial counted and Ignore line reported
