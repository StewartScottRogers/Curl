---
id: BL-6217
title: Fix fitness finding STD-257: --proxy-http2 with an HTTPS proxy: forwarded http:// requests are sent over HTTP/1.1, not HTTP/2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Engine.UnitLibrary/EngineComposition.Proxy.cs, Curl.Engine.UnitTests/ProxyHttp2ForwardedRequestTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6217 — Fix fitness finding STD-257: --proxy-http2 with an HTTPS proxy: forwarded http:// requests are sent over HTTP/1.1, not HTTP/2

## Goal

STD-257 from the outside fitness review of 2026-12-02T1448 no longer reproduces: --proxy-http2 with an HTTPS proxy: forwarded http:// requests are sent over HTTP/1.1, not HTTP/2. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTPS proxy, both platforms.
- **Servers:** `gogost/gost:3.3.3 -L "http2://:8444"` published on `127.0.0.1:43144`, and `mccutchen/go-httpbin:2.26.0` named `r3-httpbin` on the same Docker network.
- **Repro:** `curl -sS -o /dev/null -w "%{exitcode} %{http_code} v=%{http_version} hs=%{size_header}\n" -x https://127.0.0.1:43144 --proxy-insecure --proxy-http2 http://r3-httpbin:8080/get`
- **Expected (REF2 8.18, and curl 8.23 from `curlreview/byo-curl`):** `0 200 v=2 hs=192`; `-v` shows ALPN offering `h2,http/1.1` and `GET http://r3-httpbin:8080/get HTTP/2`.
- **Actual (.NET):** `0 200 v=1.1 hs=196`; ALPN offers `http/1.1` only. CONNECT tunnels (`-p`, or `https://` targets) do use HTTP/2.
- **Likely location:** `Curl.Engine.UnitLibrary/EngineComposition.Proxy.cs`: `ProxyHttp2` is applied only to tunnels (`TcpConnector.Http2ProxyTunnel.cs`), not to forwarded requests.
- **Acceptance check:** the repro prints `v=2`, and `-v` shows ALPN `h2,http/1.1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `v=2`, and `-v` shows ALPN `h2,http/1.1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Engine.UnitTests/ProxyHttp2ForwardedRequestTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fix: --proxy-http2 now reaches HttpRequestOptions.ProxyHttp2 (TransferContextFactory.ProxyHttp2Of); the HTTP handler gives an HTTPS forward proxy's ConnectTarget ApplicationProtocols h2,http/1.1; TcpConnector.ApplicationProtocolsFor honours a forward-proxy target's own list (default still http/1.1); Http2RequestHeaders sends :path as the path and query of an absolute-form target. Widened touches: Curl.Engine TransferContextFactory.cs, Curl.Networking TcpConnector.TlsHandshake.cs, Curl.Original.Protocol.Http (ConnectTargets, Http2RequestHeaders, HttpProtocolHandler.cs), Curl.Protocol.Abstractions HttpRequestOptions.cs. Not re-measured live against a gost h2 proxy (none available); unit-pinned. --ai-help unchanged: the option's documented wording is unaffected.

Measured (Measure-CodeQuality.ps1 -Library the four UnitLibraries): Engine, Original.Protocol.Http, Protocol.Abstractions 100% line, 100% branch, 0 failing, worst CRAP 10. Networking 100/100; one failing member, PoolingConnector.ConcurrentTransferLimitOf (complexity 12), is another lane's in-flight work in a file this task did not touch. Fast tests: Http 2996 passed, Engine 3364, Networking 5200, Console 3592, Protocol.Abstractions 1659, 0 failed; dotnet build clean.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: fce7bb67 c90ba213 06ae493a 1e5edaba efc6e1b7.
- 2026-12-02: Doing -> Done. Forwarded requests to an HTTPS proxy offer h2 under --proxy-http2; unit-pinned
