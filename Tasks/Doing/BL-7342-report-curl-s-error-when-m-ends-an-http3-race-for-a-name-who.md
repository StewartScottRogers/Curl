---
id: BL-7342
title: Report curl's error when -m ends an --http3 race for a name whose TCP attempt was refused
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7342 — Report curl's error when -m ends an --http3 race for a name whose TCP attempt was refused

## Goal

`curl --http3 -m` against `localhost`, UDP silent and TCP refused, fails with the message curl 8.24.0 prints.

## Context

Measured twice on Windows, 2026-12-24, with `curl -sS -v -k --http3 -m 4 https://localhost:PORT/`: curl 8.24.0 ends with `curl: (28) Connection timed out after 4000 milliseconds`; Curl with `Failed to connect to localhost:PORT after N ms: Could not connect to server`. For `127.0.0.1` both print the `Failed to connect to` message. Start in `HttpProtocolHandler.QuicRacing.cs` (`AfterQuicFailed`).

## Acceptance criteria

- [ ] Measured again with curl 8.24.0, for a name with two addresses and for an IP address, on Windows and Linux.
- [ ] A unit test pins each message.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 4123280e a32d373e c271975f.
