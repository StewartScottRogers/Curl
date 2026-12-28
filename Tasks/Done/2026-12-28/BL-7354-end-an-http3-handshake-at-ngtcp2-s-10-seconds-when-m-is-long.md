---
id: BL-7354
title: End an --http3 handshake at ngtcp2's 10 seconds when -m is longer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Connectors.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7354 — End an --http3 handshake at ngtcp2's 10 seconds when -m is longer

## Goal

With -m above 10 seconds, a silent QUIC server fails --http3-only after about 10 seconds with exit 55, as curl 8.24.0 does.

## Context

Measured on Windows, 2026-12-24 (session lane 5), UDP bound and silent on 127.0.0.1: `curl -sS -k --http3-only -m 25 https://127.0.0.1:P/`: curl 8.24.0 exits 55 after 10016 ms, `Failed to connect to 127.0.0.1:P after 10016 ms: Failed sending data to the peer`; Curl exits 28 after 25020 ms, `Connection timed out after 25020 milliseconds`. Without -m both exit 55 at 10 seconds. Only read, not proven: `QuicDialer` takes a connect limit to replace the 10 second handshake timeout.

## Acceptance criteria

- [x] The command above gives curl 8.24.0's exit code and message.
- [x] A focused unit test pins it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit ed5462425f. Cause: under a -m shorter than the connect timeout, `QuicDialer` gave the handshake all of -m in place of ngtcp2's 10 seconds. Fix: -m no longer replaces that timeout; a given --connect-timeout still does. The connector learns whether one was given from `GivenConnectTimeout` (renamed from `TracedConnectTimeout`, which held exactly that), so the one-line change in `EngineComposition.Connectors.cs` was added to `touches`. No ADR: it is curl's measured behaviour.

Measured 2026-12-26 on Windows, curl 8.24.0 against the built Curl, `-sS -k --http3-only`, same exit code and message (milliseconds apart) in every case: silent UDP port with -m 25 (55), -m 7 (28), no -m (55), --connect-timeout 3 and 14 (28), --connect-timeout 30 -m 13 (28), --connect-timeout 14 -m 25 (28); a loopback Kestrel HTTP/3 server with -m 25, -m 7, none and --connect-timeout 3 (0), and answering after 12 s with -m 25 and none (0) and -m 7 (28). Not measured on Linux or macOS.

Tests: `QuicHandshakeTimeoutBesideMaxTimeTests`, on `ManualTimeProvider`. They were not run against the code before the fix, where the first would wait for ever.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 3c15e3db c1c60e77 c271975f.
- 2026-12-26: Doing -> Done. CI run 52044000204 passed
