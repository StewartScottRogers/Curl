---
id: BL-6460
title: Fix fitness finding EXT-153: `-x` / `ALL_PROXY` are silently ignored for coap/coaps, dns (UDP and `--dns-transport tcp`) and webtransport; traffic goes straight to the target
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap, Extended/Protocols/DnsQuery, Extended/Protocols/WebTransport]
requirement: none
created: 2026-12-05
completed:
---
# BL-6460 — Fix fitness finding EXT-153: `-x` / `ALL_PROXY` are silently ignored for coap/coaps, dns (UDP and `--dns-transport tcp`) and webtransport; traffic goes straight to the target

## Goal

EXT-153 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `-x` / `ALL_PROXY` are silently ignored for coap/coaps, dns (UDP and `--dns-transport tcp`) and webtransport; traffic goes straight to the target. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-153`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs each, Windows) · **Area:** extended protocols coap, coaps, dns, webtransport · **Flag:** weakens security (the proxy the user asked for is bypassed without notice)
- **Setup:** a TCP listener on `127.0.0.1:27605` that prints every byte it receives, used as the "proxy". Targets: `curlreview/coap:1` on 27683/udp, a Python UDP DNS server on 27553, `martenseemann/webtransport-go-interop:v0.14.0` on 27443/udp.
- **Repro:**
  - `curl-port -s -m 4 -x http://127.0.0.1:27605 coap://127.0.0.1:27683/ -o NUL -w "%{exitcode}"` → `0`; the proxy sees nothing (same with `-x socks5://127.0.0.1:27605`)
  - `ALL_PROXY=http://127.0.0.1:27605 curl-port -s dns://127.0.0.1:27553/ok.example` → exit 0; the proxy sees nothing
  - `curl-port -v -x http://127.0.0.1:27605 --dns-transport tcp dns://127.0.0.1:27553/ok.example` → `curl: (7) Failed to connect to 127.0.0.1:27553` (a direct TCP connect)
  - `curl-port -x http://127.0.0.1:27605 --cacert cert.pem -d "GET hello.txt" webtransport://127.0.0.1:27443/ep1` → the file's content, exit 0 (a direct QUIC connection)
- **Expected:** every TCP extended protocol tried (redis, nats, amqp, amqp1, mqtt5, mqtt5+ws, stomp, xmpp, kafka, grpc, mcp, signalr, socketio) sends `CONNECT host:port` to the proxy, and the port's `tftp://` uses CONNECT-UDP through an HTTP proxy (`GET http://proxy/.well-known/masque/udp/<host>/<port>/` with `Upgrade: connect-udp`). The coap, dns and webtransport help and docs say nothing about proxies being ignored. These schemes should go through the proxy (CONNECT for DNS over TCP, CONNECT-UDP for CoAP, UDP DNS and WebTransport) or refuse with a non-zero exit and a message.
- **Actual:** a direct connection, exit 0, no warning.
- **Likely location:** `Extended/Protocols/Coap/` (`CoapProtocolHandler.cs`, the UDP/DTLS dial); `Extended/Protocols/DnsQuery/` (UDP and TCP dial; `DnsQueryContext.Proxy` is passed in but never used); `Extended/Protocols/WebTransport/` (`WebTransportQuicDialer.cs`).
- **Acceptance check:** with the capture listener as `-x` (and as `ALL_PROXY`), each repro either logs a `CONNECT` or a `GET …/.well-known/masque/udp/…` request at the listener, or fails with a non-zero exit and a message that the proxy is not supported for the scheme. None connects directly.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] with the capture listener as `-x` (and as `ALL_PROXY`), each repro either logs a `CONNECT` or a `GET …/.well-known/masque/udp/…` request at the listener, or fails with a non-zero exit and a message that the proxy is not supported for the scheme. None connects directly.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): the fixed library's own `.UnitTests` project (it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: cae8a826 16b9eb36 06ae493a efc6e1b7.
