---
id: BL-7616
title: Name curl 8.24.0 in the Surly.Curl.Api package text
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api/Curl.Api/README.md]
requirement: none
created: 2026-12-29
completed:
---
# BL-7616 — Name curl 8.24.0 in the Surly.Curl.Api package text

## Goal

Every packed README names the curl version that Curl matches, 8.24.0.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. `Hosts/Api/Curl.Api/README.md:3` says 8.22.0, the Libcurl README 8.24.0. The text ships in `Surly.Curl.Api`, and a published version cannot be changed.

## Acceptance criteria

- [ ] Every text that ships in a package, an archive or on a download page is searched for an older target version, and each is right.
- [ ] A test or build check fails when a packed README names another version than the one `curl -V` gives.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1777c294 1785e165 c271975f efc6e1b7.
