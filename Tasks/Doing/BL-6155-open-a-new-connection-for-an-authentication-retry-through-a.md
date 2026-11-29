---
id: BL-6155
title: Open a new connection for an authentication retry through a forwarding proxy under --http2-prior-knowledge, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionExchange.cs, Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerPriorKnowledgeProxyTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6155 — Open a new connection for an authentication retry through a forwarding proxy under --http2-prior-knowledge, as curl does

## Goal

A request repeated within one transfer, such as a proxy authentication retry, opens a new connection when `--http2-prior-knowledge` was ignored for a forwarding proxy, as curl 8.18.0 does.

## Context

Found while doing BL-6152. Measured with curl 8.18.0s nghttp2 build (`Record-CurlExchange.ps1 -Script`): `-v -x http://127.0.0.1:P --proxy-digest -U u:p --http2-prior-knowledge http://a/` answered 407 writes `Connection #0 to host ... left intact`, `Issue another request to this URL: http://a/`, `Hostname 127.0.0.1 was found in DNS cache`, then connects again and writes `Ignoring HTTP/2 prior knowledge due to proxy` and `using HTTP/1.x` before the authenticated request: curl wants HTTP/2 alone, so it does not reuse an HTTP/1.x connection. Curl sends the retry on the same connection (`RetryOnSameConnection`, `HttpProtocolHandler.ConnectionExchange.cs`). Reuse by a later transfer is already refused by the pool (BL-6147, ADR-1491). Measure the other same-connection retries (redirect with `-L`, NTLM) before pinning them.

## Acceptance criteria

- [ ] A unit test shows the authenticated retry of that command going out on a second connection, with the measured `-v` lines in order.
- [ ] Without prior knowledge, and to an origin reached directly, the retry still goes on the same connection.
- [ ] `dotnet build` is clean, the fast tests pass, and `Curl.Original.Protocol.Http.UnitLibrary` keeps 100% line and branch coverage.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 9a8ccbc8 3c078102 4a08a4be.
