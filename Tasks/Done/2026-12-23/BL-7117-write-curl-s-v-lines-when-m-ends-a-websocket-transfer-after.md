---
id: BL-7117
title: Write curl's -v lines when -m ends a WebSocket transfer after the 101
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7117 — Write curl's -v lines when -m ends a WebSocket transfer after the 101

## Goal

Under -v, a WebSocket transfer that -m ends after the 101 writes the same * lines as curl.

## Context

Found in BL-7010. Measured 2026-12-22 on Windows with curl -sS -v -m 2 -I against a server that sends the 101 and stays open: Git for Windows curl 8.22.0 writes "* Operation timed out after N milliseconds with 0 bytes received" and "* closing connection #0" before the curl: (28) line; the built curl.exe writes only the curl: (28) line. Only read, not measured: the frames path (without -I) passes the cancellation on the same way, and the lines may belong in the engine instead of the handler. Re-measure with curl 8.24.0.

## Acceptance criteria

- [x] A unit test pins both lines, in curl's order, for a WebSocket transfer cancelled after the 101 under -v.
- [x] Changed libraries stay inside the four quality gates and their fast tests pass.

## Notes

- 2026-12-23 (lane 7). Commit c941cfba5d: the handler puts `closing connection #n` on the cancellation and the engine writes it after the timeout message; this covers -m and -Y, before and after the 101. Measured on curl 8.24.0 (Windows) during BL-7055: both lines in every such case. Unit tests: WsCancelledTransferClosingLineTests (Ws) and CurlCommandRunnerWsTimeLimitTests (both lines in order); both failed before the fix. Ws 529, Console 3914, Conformance 4711 passed; library at 100% line and branch, 0 failing members. The solution-wide build and test were not run.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a5b81dec 9d90c317.
- 2026-12-23: Doing -> Done. CI run 51392849257 passed
