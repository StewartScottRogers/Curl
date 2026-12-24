---
id: BL-7339
title: Store and use compression dictionaries only over https
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/CompressionDictionary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7339 — Store and use compression dictionaries only over https

## Goal

`--compression-dictionary` neither stores nor uses a dictionary over plain `http`, as RFC 9842 section 8 requires.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 4. Reported, not measured here: over `http://shop.example` the second download was 94 bytes, not 637, so the dictionary was stored and used.

## Acceptance criteria

- [ ] Over `http` no dictionary is stored, none is offered, and the body is as without the option; over `https` nothing changes.
- [ ] An ADR says whether loopback `http` is an exception and why, and the option help and `--ai-help` say what holds.
- [ ] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [ ] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fb1ad6dc 4610e781 342a5f31 24bacccb c271975f.
