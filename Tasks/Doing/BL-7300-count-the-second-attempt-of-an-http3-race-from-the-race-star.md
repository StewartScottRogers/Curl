---
id: BL-7300
title: Count the second attempt of an --http3 race from the race start in its Failed to connect line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7300 — Count the second attempt of an --http3 race from the race start in its Failed to connect line

## Goal

The `-v` lines of the TCP attempt beside QUIC read as curl's.

## Context

Measured by BL-7280 on 2026-12-23 with curl 8.24.0, UDP silent, TCP closed: curl writes TCP's `Failed to connect to ... after 101 ms`, counted from the race's start; Curl writes 19 ms on Windows and 40 ms on Linux, counted from the TCP attempt's own. Curl also writes `Hostname 127.0.0.1 was found in DNS cache` before the TCP attempt, which curl does not. With `--connect-timeout 0.3` and both silent, Curl's TCP attempt ends without a `Failed to connect to` line.

## Acceptance criteria

- [ ] Measured again with curl 8.24.0 for a name and an IP address.
- [ ] Unit tests pin the milliseconds and the absent cache line.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fe874c60 82b54bdd c271975f.
