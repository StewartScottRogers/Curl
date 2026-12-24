---
id: BL-7338
title: Return the response headers from Curl.Api when the dpop extension option is set
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api, Extended/Features/Dpop]
requirement: none
created: 2026-12-24
completed:
---
# BL-7338 — Return the response headers from Curl.Api when the dpop extension option is set

## Goal

`CurlResponse.Headers` holds the response headers whatever extension options a request sets.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 3. Reported, not measured here: with `ExtensionOptions = [new("dpop", "client.pem")]` the status and body are right and `Headers` is empty, on a 401 too, so a caller cannot read `WWW-Authenticate` or `DPoP-Nonce`.

## Acceptance criteria

- [ ] `Headers` is filled with `dpop` set, for a 200, a 401 and the final answer after a nonce retry.
- [ ] Every other extension option that wraps the HTTP exchange is checked the same way, and Notes lists them.
- [ ] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [ ] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2494c2bb e617b62a 342a5f31 24bacccb c271975f.
