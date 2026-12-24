---
id: BL-7340
title: Write the --oauth2-pkce sign-in address where --stderr points
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/OAuth2, Hosts/Curl/Curl.Console]
requirement: none
created: 2026-12-24
completed:
---
# BL-7340 — Write the --oauth2-pkce sign-in address where --stderr points

## Goal

The sign-in address of `--oauth2-pkce` goes to the `--stderr` file with everything else curl writes to standard error.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 5. Reported, not measured here: the address is on the real standard error and not in the file, twice of two.

## Acceptance criteria

- [ ] With `--stderr <file>` the address is in the file, and with `--stderr -` on standard output; without the option nothing changes.
- [ ] Other extensions that write to standard error are checked for the same fault, and Notes lists them.
- [ ] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [ ] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 9248b67a e9604a92 342a5f31 24bacccb c271975f.
