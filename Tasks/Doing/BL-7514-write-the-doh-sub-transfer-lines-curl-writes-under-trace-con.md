---
id: BL-7514
title: Write the DoH sub-transfer lines curl writes under --trace-config network
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7514 — Write the DoH sub-transfer lines curl writes under --trace-config network

## Goal

curl --trace-config network writes the same [DoH] lines in Curl as curl 8.24.0 does for a look-up over DoH.

## Context

Found in the BL-7454 follow-up: for one look-up curl 8.24.0 writes about 147 [DoH] lines under --trace-config network and Curl 56. Measure against curl 8.24.0 with a DoH server on this computer. ADR-2001 already leaves poll lines out.

## Acceptance criteria

- [ ] A unit test pins the [DoH] lines for one look-up, apart from those ADR-2001 leaves out.
- [ ] Changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 344f3059 aa16e487.
