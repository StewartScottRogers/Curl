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
completed: 2026-12-24
---
# BL-7339 — Store and use compression dictionaries only over https

## Goal

`--compression-dictionary` neither stores nor uses a dictionary over plain `http`, as RFC 9842 section 8 requires.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 4. Reported, not measured here: over `http://shop.example` the second download was 94 bytes, not 637, so the dictionary was stored and used.

## Acceptance criteria

- [x] Over `http` no dictionary is stored, none is offered, and the body is as without the option; over `https` nothing changes.
- [x] An ADR says whether loopback `http` is an exception and why, and the option help and `--ai-help` say what holds.
- [x] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [x] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24 (session lane 2), commit `fix(compression-dictionary): BL-7339 ...`, ADR-1935 (loopback http is not an exception).
- Cause: the hook took part in http transfers as in https ones. Now a dictionary is stored only from an https effective URL and offered only on an https request; option help and `--ai-help` / `--extended-help` say https only.
- Five new tests failed before the fix. After: CompressionDictionary.UnitTests 206 passed, 1 skipped; Extension.Composition.UnitTests 99; Conformance.Extended.UnitTests 1753 passed, 1 skipped; 0 failing members.
- Built Curl, two downloads of http://shop.example with the option, after the last code change: 200 637 bytes both times, no Available-Dictionary sent, no store directory, on Windows and Linux (WSL Ubuntu). https not run against a server; the unit tests cover it.
- Not covered: an https request that `-L` follows to http still sends the dictionary headers to that hop (ADR-1935); filed as its own task.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: fb1ad6dc 4610e781 342a5f31 24bacccb c271975f.
- 2026-12-24: Doing -> Done. CI run 51662325923 passed
