---
id: BL-7073
title: Match curl 8.24.0's -v lines and late-close text for --proxy-http2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Http2ProxyTunnel.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-28
---
# BL-7073 — Match curl 8.24.0's -v lines and late-close text for --proxy-http2

## Goal

The `-v` output of `--proxy-http2` equals curl 8.24.0's.

## Context

Left over from BL-6979: the lines still use curl 8.18 wording and omit `received GOAWAY`; and on Linux the text differs when the proxy closes after the target's TLS handshake (exit 56 in both).

## Acceptance criteria

- [x] The `-v` lines of a working tunnel, a refused one and a GOAWAY, and the late-close text on Linux, equal curl 8.24.0's.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in 7192859df7. curl 8.24.0 measured on Windows (official LibreSSL build) and Linux (`curlimages/curl:8.24.0`) against local
mocks: `Record-CurlExchange.ps1 -Tls -Http2`, `-Http2Origin alpn -Http2Frames` for GOAWAY, and a throwaway C# h2 proxy for the close
after the target's handshake.

- Both platforms: `Establishing HTTP/2 proxy tunnel to host:port`; `CONNECT Response Status N`, `Response Headers (n total):` and
  `  name: value` per field; `CONNECT tunnel established, response N`; `CONNECT phase completed for HTTP/2 proxy`; and
  `received GOAWAY, error=E, last_stream=L` whenever a GOAWAY is read.
- Linux, TLS target, proxy sends close_notify after the handshake: exit 56, `OpenSSL SSL_read: SSL_ERROR_SYSCALL, errno 0`
  (re-measured: ours now writes it). Windows keeps exit 56's own text, matching Schannel as before.
- Not copied: in the Linux runs where the close has no close_notify, or follows a GOAWAY, curl writes further `-v` lines after the
  ones above (`Failed receiving HTTP2 proxy data`, `OpenSSL SSL_read: SSL_ERROR_SYSCALL, errno 0`). Exit code and error text match.

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: ce92f3e2 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52298016426 passed
