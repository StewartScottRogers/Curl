---
id: BL-7381
title: Report a reset as Recv failure on Linux when a held-up write is told of it before the read
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-27
---
# BL-7381 — Report a reset as Recv failure on Linux when a held-up write is told of it before the read

## Goal

On Linux a TCP reset that ends a transfer whose write is held up is always `Recv failure: Connection reset by peer`, exit 56, as curl 8.24.0 gives it.

## Context

Measured by session lane 6 on 2026-12-24 on Linux during BL-7362: a 64 MB HTTP/2 upload with `-H Expect:` to a server on the same computer that opens 1 GB windows, stops reading and resets the connection a second later. curl 8.24.0 is exit 56, `Recv failure: Connection reset by peer`, over cleartext and TLS. Curl is exit 16, `Error in the HTTP2 framing layer`, over cleartext and exit 56, `Unexpected TLS EOF (missing close_notify)`, over TLS 1.3. On Windows Curl matches.

Linux tells one call only of the reset. When that is the held-up send, the read finds an end of the connection. Taking the failure of the last write in `ReadAheadConnectionStream` gave curl's answer in only 7 of 20 runs, because the read often ends before the write's failure is known. The place for it is the connection over the socket, which can tell a reset from a close: after a reset the socket polls writable, and the write under way is sure to end. HTTP/1.1 was not measured.

## Acceptance criteria

- [x] Curl gives curl 8.24.0's exit code and message in the case above, over cleartext and TLS, and over HTTP/1.1 and HTTP/2, in each of 20 runs.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit `fix(networking): BL-7381 ...`; ADR-1995.
- Still happened before the fix. Linux (Docker, 4 processors, loopback only, `--network none`), 64 MB `-H Expect:` upload to a server that stops reading and resets a second later, 20 runs each. curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`): 56 `Recv failure: Connection reset by peer`, 20 of 20 for HTTP/1.1 and HTTP/2, cleartext and TLS. Curl before: HTTP/1.1 52 `Empty reply from server`, HTTP/1.1 over TLS 56 `Unexpected TLS EOF (missing close_notify)`, h2c 16; HTTP/2 over TLS did not finish within the run's 500 s.
- Curl after: 56 `Recv failure: Connection reset by peer`, 20 of 20 in all four. Curl was a self-contained linux-x64 publish run by the JIT, not native AOT (no Linux AOT toolchain on this computer).

## Log

- 2026-12-24: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 3012b5c2 47f88e4b c271975f.
- 2026-12-27: Doing -> Done. CI run 52102725360 passed
