---
id: BL-6152
title: Ignore --http2-prior-knowledge for a forwarding HTTP proxy and speak HTTP/1.x to it, as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionExchange.cs, Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerPriorKnowledgeProxyTests.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.HeadExchange.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Curl.Original.Protocol.Http.UnitLibrary/HttpConnectionInfoLines.cs, Documentation/Planning/Decisions/ADR-1491-the-pool-judges-reuse-by-the-http-version-a-connection-speaks.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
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

- [x] A unit test shows a forward-proxy request under prior knowledge written as HTTP/1.1, with no HTTP/2 session left on the connection.
- [x] `-v` writes the measured lines in curl's order, pinned by a test.
- [x] Prior knowledge straight to an `http://` origin and through a tunnel behaves as the measured curl does.
- [x] `dotnet build` is clean, the fast tests pass, and `Curl.Original.Protocol.Http.UnitLibrary` keeps 100% line and branch coverage.

## Notes

- Measured 2026-11-29, curl 8.18.0 nghttp2 build, `Record-CurlExchange.ps1`, all with `--http2-prior-knowledge -v`:
  - `-x http://` and `-x https://` forwarding `http://a/`: `Established connection ...`, `Ignoring HTTP/2 prior knowledge due to proxy`, `using HTTP/1.x`, `GET http://a/ HTTP/1.1` with `Proxy-Connection: Keep-Alive`, exit 0.
  - `-p -x http://` (tunnel): `using HTTP/2`, the `PRI` preface after the 200, no Ignoring line (exit 16 against an HTTP/1.1 peer).
  - `-k https://` where TLS agreed no ALPN: `ALPN: server did not agree on a protocol. Uses default.`, `using HTTP/2`, the preface, exit 16. Curl already did this.
  - `http://` origin direct: HTTP/2 from the first byte. Curl already did this.
  - A second URL, and a 407 digest retry, through the forwarding proxy open a new connection, which writes the Ignoring line again. For a later URL the pool already refuses reuse (BL-6147). The same-transfer retry still reuses in Curl: filed as BL-6153.
- The `-v` output of the built `curl.exe` for the forwarding-proxy command matched real curl line for line (User-Agent version aside).
- `touches` widened: HeadExchange.cs and ResponseExchange.cs (the line is written where `using HTTP/1.x` is), HttpConnectionInfoLines.cs (the line's text), ADR-1491 (its addendum said the handler still starts HTTP/2). No task in Doing named any of them.
- The forwarding-proxy connection still holds the ordinary `Http1VersionSeen` record; the criterion is that no `Http2Session` is left.
- Quality run for the library: 100% line, 100% branch, 0 failing members, worst CRAP 10. Build clean, fast tests green. Tests use in-memory fakes only, so they are platform-neutral.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: c0cee239 0fcf2789 8eed661e 4a08a4be.
- 2026-11-29: Doing -> Done. A forwarding proxy is spoken HTTP/1.x under --http2-prior-knowledge, with the Ignoring line curl writes
