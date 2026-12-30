---
id: BL-7629
title: Count a preemptive proxy Digest answer under -Z as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7629 — Count a preemptive proxy Digest answer under -Z as curl does

## Goal

Under `-Z`, a preemptive proxy Digest answer carries the `nc` curl 8.24.0 sends.

## Context

Measured during BL-7622: under `-Z` curl's preemptive proxy answer counts `nc=00000002`; Curl sends `00000001`.

## Acceptance criteria

- [ ] The `nc` values of curl 8.24.0 and Curl are the same for two `-Z` transfers through one Digest proxy, pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 3fe8797a c271975f efc6e1b7.
