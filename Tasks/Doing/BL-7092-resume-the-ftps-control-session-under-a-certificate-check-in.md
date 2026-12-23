---
id: BL-7092
title: Resume the FTPS control session under a certificate check in Curl.Api too
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api]
requirement: none
created: 2026-12-22
completed:
---
# BL-7092 — Resume the FTPS control session under a certificate check in Curl.Api too

## Goal

An FTPS transfer through `Curl.Api` with a certificate check active works against a server that requires session reuse, as it does in the console.

## Context

Left over from BL-7069 (4c6fa1272d, ADR-1690): the console sets the new option, `Curl.Api` does not. See also BL-7063. That lane also notes that a control connection which does not know its local address resumes nothing under a check.

## Acceptance criteria

- [ ] A `Curl.Api` test shows the data connection offers the control connection's session while a check is active.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fc2e9d0b c271975f efc6e1b7.
