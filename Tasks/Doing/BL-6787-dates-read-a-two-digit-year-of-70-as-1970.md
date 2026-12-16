---
id: BL-6787
title: Dates read a two-digit year of 70 as 1970
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlDateParser.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6787 — Dates read a two-digit year of 70 as 1970

## Goal

A date such as `Thu, 01-Jan-70 00:00:00 GMT` is January 1st 1970, so two-digit years run from 1970 to 2069, as in curl 8.24.0.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `parsedate: treat two-digit year 70 as 1970 [359]`. No upstream case reaches it.

Measured with this repository's build: `curl -s -z "Thu, 01-Jan-70 00:00:00 GMT" file:///C:/path/h.txt` prints nothing (the year is read as 2070, so the file is older than the condition), while `-z "Thu, 01 Jan 1970 00:00:00 GMT"` prints the file; with the fix both print the file. `CurlDateParser`'s documentation says "a year below 100 being 1971-2070"; it becomes 1970-2069. `69` stays 2069.

## Acceptance criteria

- [ ] `curl -s -z "Thu, 01-Jan-70 00:00:00 GMT" file:///.../h.txt` prints the file, and `-z "Thu, 01-Jan-69 00:00:00 GMT"` still prints nothing; the cookie `expires=Thu, 01-Jan-70 ...` is read as the epoch, shown by a unit test.
- [ ] The doc comment of `CurlDateParser` says 1970-2069.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 8c0c6a7d beecece0 095c3e65 b1ad44ec.
