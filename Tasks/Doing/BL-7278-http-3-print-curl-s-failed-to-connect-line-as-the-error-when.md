---
id: BL-7278
title: HTTP/3: print curl's Failed to connect line as the error when a silent server ends at the 10 s handshake timeout
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7278 — HTTP/3: print curl's Failed to connect line as the error when a silent server ends at the 10 s handshake timeout

## Goal

HTTP/3 against a silent server without --connect-timeout ends in exit 55 with the same error text as curl 8.24.0.

## Context

Measured by BL-7130 on Windows, 2026-12-23, `--http3-only -sSv -k` against a UDP socket that never answers: curl prints `* ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`, `* Failed to connect to 127.0.0.1:<p> after 10035 ms: Failed sending data to the peer`, `curl: (55) Failed to connect to 127.0.0.1:<p> after 10035 ms: Failed sending data to the peer`. Curl prints the same `-v` lines but `curl: (55) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`. Existing tests in `TcpConnectorQuicTests` and `HttpProtocolHandlerTests.Http3` pin the current text.

## Acceptance criteria

- [ ] The exit 55 error is the `Failed to connect to` line, pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: d022a8c5 c271975f.
