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
completed:
---
# BL-7543 — Write curl 8.24.0's -v lines for an HTTP/2 proxy tunnel

## Goal

The `-v` output of an HTTP/2 proxy tunnel equals curl 8.24.0's.

## Context

Found by BL-7531. `TcpConnector.Http2ProxyTunnel.cs` writes curl 8.18.0's lines. curl 8.24.0 (Linux) writes `Establishing HTTP/2 proxy tunnel to H`, `Proxy auth using Basic with user 'a'`, `CONNECT Response Status 200` (with `proxy-authenticate:` on a 407), `CONNECT tunnel established, response 200`, `CONNECT phase completed for HTTP/2 proxy`.

## Acceptance criteria

- [ ] The lines for a 200 and a 407 answer equal curl 8.24.0's, measured on Windows and Linux, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 467c24b3 c271975f.
