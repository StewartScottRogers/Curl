---
id: BL-7355
title: Name the local address and port in the -v line of a refused connect on Linux
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-24
completed:
---
# BL-7355 — Name the local address and port in the -v line of a refused connect on Linux

## Goal

On Linux, the -v line of a refused connect names the local address and port curl names.

## Context

Measured in WSL, 2026-12-24 (session lane 5): curl 8.21.0 writes `connect to 127.0.0.1 port P from 127.0.0.1 port 59884 failed: Connection refused`; a linux-x64 build of Curl writes `from 0.0.0.0 port 0`. On Windows both write `from 0.0.0.0 port N`. Not measured with 8.24.0 on Linux.

## Acceptance criteria

- [ ] A refused loopback connect on Linux gives the local address and port in the line.
- [ ] A focused unit test pins it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 7881dbe1 c1c60e77 c271975f.
