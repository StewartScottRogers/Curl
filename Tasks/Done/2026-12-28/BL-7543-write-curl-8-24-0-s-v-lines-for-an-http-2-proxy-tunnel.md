---
id: BL-7543
title: Write curl 8.24.0's -v lines for an HTTP/2 proxy tunnel
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7543 — Write curl 8.24.0's -v lines for an HTTP/2 proxy tunnel

## Goal

The `-v` output of an HTTP/2 proxy tunnel equals curl 8.24.0's.

## Context

Found by BL-7531. `TcpConnector.Http2ProxyTunnel.cs` writes curl 8.18.0's lines. curl 8.24.0 (Linux) writes `Establishing HTTP/2 proxy tunnel to H`, `Proxy auth using Basic with user 'a'`, `CONNECT Response Status 200` (with `proxy-authenticate:` on a 407), `CONNECT tunnel established, response 200`, `CONNECT phase completed for HTTP/2 proxy`.

## Acceptance criteria

- [x] The lines for a 200 and a 407 answer equal curl 8.24.0's, measured on Windows and Linux, pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

BL-7073 had already written the tunnel's lines for 8.24.0. Two were missing: `Proxy auth using <scheme> with user '<user>'` and `<scheme> authentication problem, ignoring.` Both are added.

- Linux: every `-v` line of a 200 and a 407 answer (Basic, Digest, anyauth, stale) equals curl 8.24.0's against a local h2 proxy.
- Windows: equal too, except the `Proxy certificate:` lines, which the official 8.24.0 build (LibreSSL) writes and the Schannel build Curl matches does not.
- The 200 case's exit 28 (curl) against exit 0 (Curl) was the stand-in: it ended the data stream on the proxy side only, and curl waits for the stream to close. Envoy 1.31 closes it (`RST_STREAM`, no error), and through Envoy both exit 0 on Windows and Linux, as they do against the corrected stand-in.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 467c24b3 c271975f.
- 2026-12-28: Doing -> Done. CI run 52342448510 passed
