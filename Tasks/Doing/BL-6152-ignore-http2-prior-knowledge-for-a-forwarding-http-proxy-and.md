---
id: BL-6152
title: Ignore --http2-prior-knowledge for a forwarding HTTP proxy and speak HTTP/1.x to it, as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionExchange.cs, Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerPriorKnowledgeProxyTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6152 — Ignore --http2-prior-knowledge for a forwarding HTTP proxy and speak HTTP/1.x to it, as curl does

## Goal

Under `--http2-prior-knowledge`, a request to a forwarding HTTP proxy (no tunnel) goes out as
HTTP/1.x, with curl's `-v` line `Ignoring HTTP/2 prior knowledge due to proxy`.

## Context

Found while doing BL-6147 (ADR-1491's 2026-11-29 addendum, ADR-0871: Curl runs the HTTP/2 options
as the nghttp2 build does). `HttpProtocolHandler.SpeaksHttp2`
(`HttpProtocolHandler.ConnectionExchange.cs`) is true for prior knowledge whatever the route, so
`curl -v -x http://127.0.0.1:P --http2-prior-knowledge http://a/` sends the `PRI * HTTP/2.0`
preface to the proxy and ends in exit 16. curl 8.18.0's nghttp2 build
(`%LOCALAPPDATA%\Microsoft\WinGet\Links\curl.exe`) sends `GET http://a/ HTTP/1.1`, writes that
line then `using HTTP/1.x`, and exits 0. A tunnel (`-p`) is different: measure it, and an `https`
server that agrees no ALPN protocol under prior knowledge, before pinning either.

The pool already labels such a connection HTTP/1.x (BL-6147); the HTTP/2 session the handler leaves
on it is what makes the pool judge it HTTP/2 today.

## Acceptance criteria

- [ ] A unit test shows a forward-proxy request under prior knowledge written as HTTP/1.1, with no HTTP/2 session left on the connection.
- [ ] `-v` writes the measured lines in curl's order, pinned by a test.
- [ ] Prior knowledge straight to an `http://` origin and through a tunnel behaves as the measured curl does.
- [ ] `dotnet build` is clean, the fast tests pass, and `Curl.Original.Protocol.Http.UnitLibrary` keeps 100% line and branch coverage.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c0cee239 0fcf2789 8eed661e 4a08a4be.
