---
id: BL-7454
title: Write curl 8.24.0's [DNS] cache look-up, resolver and get-result lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-27
completed:
---
# BL-7454 — Write curl 8.24.0's [DNS] cache look-up, resolver and get-result lines

## Goal

Under `--trace-config dns` and `all`, Curl writes the `[DNS]` lines curl 8.24.0 writes that BL-7442 left out.

## Context

BL-7442 changed the wording of the lines Curl already wrote. Its Notes list the lines still missing, as measured: `cache lookup`, `hostip_resolv started`, the poll lines, the DoH `probe done` lines and `get Nth result` as happy eyeballing asks for addresses. Split it further if one run cannot take all of it.

## Acceptance criteria

- [ ] The lines in BL-7442's "Still missing" list are written, apart from times and poll repeats, and unit tests pin them, inside the quality gates.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 54191eb1.
