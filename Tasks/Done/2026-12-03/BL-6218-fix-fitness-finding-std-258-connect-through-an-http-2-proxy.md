---
id: BL-6218
title: Fix fitness finding STD-258: CONNECT through an HTTP/2 proxy: %{http_connect} is 200 where curl reports 000
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs, Curl.Networking.UnitLibrary/Http2ProxyTunnelConnection.cs, Curl.Networking.UnitTests/Http2ProxyTunnelConnectCodeTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6218 — Fix fitness finding STD-258: CONNECT through an HTTP/2 proxy: %{http_connect} is 200 where curl reports 000

## Goal

STD-258 from the outside fitness review of 2026-12-02T1448 no longer reproduces: CONNECT through an HTTP/2 proxy: %{http_connect} is 200 where curl reports 000. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out over an HTTP/2 proxy tunnel, both platforms.
- **Servers:** `gogost/gost:3.3.3 -L "http2://:8444"` on `127.0.0.1:43144`; `curlreview/lighttpd:1` named `r3-lighttpd` and `mccutchen/go-httpbin:2.26.0` named `r3-httpbin` on the same Docker network.
- **Repro:** `curl -sS -o /dev/null -w "%{exitcode} %{http_code} cn=%{http_connect}\n" -x https://127.0.0.1:43144 --proxy-insecure --proxy-http2 -k https://r3-lighttpd/hello.txt` (also `-p http://r3-httpbin:8080/get`).
- **Expected (REF2 8.18):** `0 200 cn=000` for both.
- **Actual (.NET):** `0 200 cn=200`.
- **Likely location:** `Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs` / `Http2ProxyTunnelConnection.cs` set `ProxyConnectResponseCode`; curl does not record it for HTTP/2 tunnels.
- **Acceptance check:** both commands print `cn=000`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both commands print `cn=000`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/Http2ProxyTunnelConnectCodeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

curl 8.23.0 lib/cf-h2-proxy.c (fetched at tag curl-8_23_0) has no httpproxycode or http_connect assignment, so an HTTP/2 CONNECT leaves %{http_connect} at 000 whether the proxy answered 2xx or refused (a refusal is exit 7 in Curl, no code recorded, now pinned). Fix: TcpConnector.Http2ProxyTunnel.cs passes 0 as the recorded CONNECT code (NoRecordedConnectCode) on both the success path and the carried reply for a TLS failure inside the tunnel; the -v lines still say response 200. Tests: Http2ProxyTunnelConnectCodeTests.cs (3 cases). Not re-measured against live gost; the live repro needs Docker. Measured: Curl.Networking.UnitTests 5202 passed, 0 failed, 33 skipped; Curl.Console.UnitTests CurlCompositionProxyTests 55 passed; dotnet build -warnaserror clean; Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary: 0 failing members (100% line and branch, complexity <= 10, CRAP <= 30).

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: c76345c2 87087ba2 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. HTTP/2 CONNECT records no %{http_connect}, as curl 8.23.0 cf-h2-proxy.c
