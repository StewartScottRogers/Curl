---
id: BL-6346
title: Match curl 8.23.0's 17-digit chunk size in a proxy CONNECT response's chunked body
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitLibrary/HttpProxyTunnelChunkedBody.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6346 — Match curl 8.23.0's 17-digit chunk size in a proxy CONNECT response's chunked body

## Goal

A chunked body in a proxy's CONNECT response is read by curl 8.23.0's chunk-size rule, as an ordinary HTTP response already is.

## Context

- BL-6343 (commit 6c58d962ce) moved `HttpChunkedDecoder` to curl 8.23.0's rule, which it measured against the Schannel reference (`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1\ucrt64\bin\curl.exe`):
  - A chunk size may be up to 17 hex digits, leading zeros included.
  - 18 or more digits fail with exit 56 and `chunk hex-length longer than 17`.
  - A 17-digit size above long.MaxValue fails with `invalid chunk size: '<digits>'`.
- `Curl.Networking.UnitLibrary/HttpProxyTunnelChunkedBody.cs` still allows 16 digits and the old message. Upstream uses one chunk parser, `lib/http_chunks.c`, for both.
- First measure the CONNECT-response case against the reference with `Record-CurlExchange.ps1`: a proxy that answers CONNECT with a non-2xx response and a chunked body whose size has 17 and then 18 digits. Then match it. Prefer sharing `HttpChunkedDecoder`'s rule over a second copy, if the libraries' references allow it.

## Acceptance criteria

- [x] Notes record the reference curl's measured exit codes and stderr for a CONNECT response with 17-digit and with 18-digit chunk sizes.
- [x] Curl matches both, with unit tests in `Curl.Networking.UnitTests`.
- [x] `dotnet build -warnaserror` is clean, the Networking fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` shows 0 members outside a gate.

## Notes

Measured with Record-CurlExchange.ps1 against curl 8.23.0 (Schannel reference): a 407 answer to CONNECT with Transfer-Encoding: chunked.
- 17 digits, '00000000000000001' (leading zeros): size 1 accepted, body skipped, exit 7 'CONNECT tunnel failed, response 407'.
- 18 digits, '000000000000000001': exit 56, 'chunk hex-length longer than 17'.
- 17 digits above long.MaxValue ('10000000000000000', '7fffffffffffffff0', also 16-digit 'ffffffffffffffff'): exit 56, 'invalid chunk size: '<digits>''.
Matches the task's assumption. Networking cannot reference the Http library, so HttpProxyTunnelChunkedBody keeps its own parser, now with limit 17 and a UInt128 parse.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 1d02129a d8083933 57de0346.
- 2026-12-03: Doing -> Done. Proxy CONNECT chunked body now allows 17 hex digits and parses wide, matching curl 8.23.0 (measured); tests and quality gates green.
