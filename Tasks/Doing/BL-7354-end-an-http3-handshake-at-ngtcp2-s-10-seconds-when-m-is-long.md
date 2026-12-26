---
id: BL-7354
title: End an --http3 handshake at ngtcp2's 10 seconds when -m is longer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7354 — End an --http3 handshake at ngtcp2's 10 seconds when -m is longer

## Goal

With -m above 10 seconds, a silent QUIC server fails --http3-only after about 10 seconds with exit 55, as curl 8.24.0 does.

## Context

Measured on Windows, 2026-12-24 (session lane 5), UDP bound and silent on 127.0.0.1: `curl -sS -k --http3-only -m 25 https://127.0.0.1:P/`: curl 8.24.0 exits 55 after 10016 ms, `Failed to connect to 127.0.0.1:P after 10016 ms: Failed sending data to the peer`; Curl exits 28 after 25020 ms, `Connection timed out after 25020 milliseconds`. Without -m both exit 55 at 10 seconds. Only read, not proven: `QuicDialer` takes a connect limit to replace the 10 second handshake timeout.

## Acceptance criteria

- [ ] The command above gives curl 8.24.0's exit code and message.
- [ ] A focused unit test pins it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 3c15e3db c1c60e77 c271975f.
