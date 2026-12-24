---
id: BL-7283
title: Write the closing Failed to connect line once after the last address over HTTP/3
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7283 — Write the closing Failed to connect line once after the last address over HTTP/3

## Goal

Under `-v` over HTTP/3 the `Failed to connect to` line is written once, after the last address failed, as in curl 8.24.0.

## Context

Seen by session lane 3 on 2026-12-23 while comparing BL-7146 on Windows with `--http3-only -v https://localhost:<port>/`, where `::1` fails before `127.0.0.1`. curl 8.24.0 writes `QUIC connect to ::1 port N failed: ...` for the first address and the `Failed to connect to localhost:N after N ms: ...` line only at the end; Curl writes that line after each address. Exit codes agree.

## Acceptance criteria

- [ ] With two addresses that fail, `-v` has one `Failed to connect to` line, after the last, and with one that fails and one that connects it has none, pinned by unit tests.
- [ ] The error message and exit code are unchanged.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 4060dfd6 8f2145da c271975f.
