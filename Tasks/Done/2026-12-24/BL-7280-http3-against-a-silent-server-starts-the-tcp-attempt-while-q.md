---
id: BL-7280
title: --http3 against a silent server starts the TCP attempt while QUIC is still pending, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7280 — --http3 against a silent server starts the TCP attempt while QUIC is still pending, as curl does

## Goal

`--http3` against a server that answers neither protocol orders its attempts as curl does.

## Context

Measured by BL-7130 on Windows, 2026-12-23, `--http3 -sSv -k --connect-timeout 1` to a UDP-only silent port: curl tries TCP while QUIC is pending (TCP refused after 102 ms, then the QUIC expiry and timeout lines; error is the TCP one). Curl printed the QUIC expiry and timeout first and only then the TCP `Trying`; same error and exit 28. Whether this shows only when the TCP port is closed was not measured.

## Acceptance criteria

- [x] A unit test pins TCP starting before the QUIC connect has ended.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in `0120aa6700` (ADR-1852). Cause: ADR-1326's 1 s cold-start allowance applied to the first QUIC attempt of every process, so TCP started 1.2 s after QUIC, or, with `--connect-timeout 1`, only after QUIC had timed out and then with a second full limit.
- Curl now reads `QuicConnectProgress`: TCP starts half the happy-eyeballs timeout after the ClientHello when the server sent nothing, else after the whole head start; both attempts share one `--connect-timeout`.
- Compared with curl 8.24.0: UDP silent with TCP closed or silent, `--connect-timeout 1`, on Windows and on Linux (published build in a container); junk-answering UDP, `--happy-eyeballs-timeout-ms 5000`, `-m 1` and no limit on Windows. Against a working HTTP/3 server (Caddy, Linux) QUIC won 5 of 5.
- Seen to fail before the fix: the 8 new race tests in `HttpProtocolHandlerTests.Http3SilentServer.cs`. Windows: Http 3449, Networking 6740, Console 3983, Conformance 4712 passed. Linux container: Http 3467 and Quic 549 passed.
- Gates: every changed member of the four libraries is inside, measured from their own unit tests only.
- Found and filed: BL-7297, BL-7298, BL-7299, BL-7300.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 114465d1 c271975f.
- 2026-12-24: Doing -> Done. CI run 51546132525 passed
