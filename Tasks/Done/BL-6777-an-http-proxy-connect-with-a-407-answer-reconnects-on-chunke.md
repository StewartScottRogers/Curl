---
id: BL-6777
title: An HTTP proxy CONNECT with a 407 answer reconnects on chunked or close-delimited bodies and honours --max-time
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnelChunkedBody.cs, Transfer/Networking/Curl.Networking.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6777 - An HTTP proxy CONNECT with a 407 answer reconnects on chunked or close-delimited bodies and honours --max-time

## Goal

CONNECT through a proxy that answers 407 with chunked or close-delimited bodies, or keeps sending the body, behaves as curl 8.24.0 does, so test2824 and test5032 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `http-proxy: reconnect on non-chunked CONNECT error framing [223]` and `http-proxy: honor timeouts while a CONNECT body arrives [242]`.

Measured: test2824 (changed, "407s with chunked and close-delimited bodies") fails at protocol line 12: upstream shows `[DISCONNECT]` before the next CONNECT because the connection must not be reused after a close-delimited 407 body; Curl sends the next `CONNECT test.remote.example.com.2824:1024` on the same connection. test5032 (new): `http://test.remote.haxx.se.5032:8990/path/5032 --proxy http://HOST:PORT --proxytunnel --max-time 2` against a proxy that keeps a 407 body arriving must exit 28; Curl exits 8.

## Acceptance criteria

- [x] test2824 passes and test5032 passes (exit 28).
- [x] Cases 2824 and 5032 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- HttpProxyTunnel.ParseReply follows curl 8.24.0's cf-h1-proxy.c: a Transfer-Encoding field on a non-2xx reply makes the latest one decide chunked, zeroes the length and, when the final coding is not chunked, the body is close-delimited so the connection is not reused (test2824). A Content-Length after a Transfer-Encoding is not read.
- An unanswered 407 with a Content-Length body is now read (DiscardBodyAsync, which checks the token each pass) so --max-time ends it with exit 28 (test5032); a body cut short ends as before.
- The sws stand-in (SwsHttpServerConnection) sends the reply then streams under stream, as sws at curl-8_24_0 does; its two unit tests were updated.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: ce98beb9 ea024fb3 095c3e65 b1ad44ec.
- 2026-12-16: Done. Cases 2824 and 5032 added to PassingUpstreamCases.txt; Networking and Conformance fast tests green.
- 2026-12-16: Doing -> Done. Cases 2824 and 5032 pass and are on the ratchet list; Networking and Conformance gates clean
