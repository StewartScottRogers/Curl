---
id: BL-7072
title: Send uploads over 64 KiB through an HTTP/2 proxy tunnel
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/Http2ProxyTunnelConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Http2TunnelFrameConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/Http2ProxyTunnelDuplexTests.cs, Transfer/Networking/Curl.Networking.UnitTests/Fakes/LiveProxyConnection.cs, Record-CurlExchange.ps1]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7072 — Send uploads over 64 KiB through an HTTP/2 proxy tunnel

## Goal

An upload larger than the 64 KiB HTTP/2 window through `--proxy-http2` succeeds, as in curl 8.24.0, and one whose tunnel is reset fails with curl's exit code.

## Context

Found and measured while fixing BL-6979: Curl exits 2 with `another read operation is pending`, because the write waits for a window update while a read is already running; curl succeeds.

## Acceptance criteria

- [x] A 1 MB upload through an HTTP/2 proxy tunnel arrives whole with exit 0, for http and https targets.
- [x] A tunnel reset during the upload gives curl 8.24.0's exit code.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a write with no HTTP/2 window left read the proxy's frames itself while the handler's own read was pending. Fixed as ADR-1710
says: the tunnel runs one receive at a time that reads and waiting writes share, and queues its sends. Commit: 83105d98a9.

Measured 2026-12-22, a 1,048,576-byte `-T` through `--proxy-insecure -k --proxy-http2 -p`:

- Before, against a Kestrel h2 CONNECT proxy (loopback, kept outside the repository): the http target timed out (exit 28 at `-m 30`),
  a reset under an https target ended the run with exit 2, `This method may not be called when another read operation is pending.` It is
  a race: other runs of the same commands passed.
- After, three rounds against that proxy: http and https targets, `-T` and `--data-binary`, exit 0 with the origin's SHA-256 equal to the
  file's; an origin that echoes the body as it comes gives the same bytes back; a reset after 200,000 bytes is exit 56 with
  `HTTP/2 stream 1 reset by server (error 0x8 CANCEL)`.
- curl 8.24.0 (`curlimages/curl:8.24.0`, OpenSSL 3.5.10, Linux), http target, reset after 200,000 bytes, with
  `Record-CurlExchange.ps1 -Tls -Http2 -Http2ResetCode <n> -RespondAfterBodyBytes 200000` (that combination is new here):
  8 and 7 give exit 56 with the text above (`0x7 REFUSED_STREAM` for 7), 0 gives exit 52. Without a reset, exit 0.
- curl 8.24.0, https target, against the Kestrel proxy, 8 runs: exit 55 with `OpenSSL SSL_write: OpenSSL/3.5.10:
  error:80000000:system library::No error information, errno 0` six times, exit 56 with the reset's text twice, as its write or its read
  met the reset first. Curl gives 56 (ADR-1710). A curl 8.24.0 for Windows with HTTP/2 was not on the machine, so Windows is not measured.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c15db578 799f64d3 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51153840884 (6589ce7658) passed build, fast tests and quality on Windows and build and tests on Linux. macOS is not yet run: no runner was free.
