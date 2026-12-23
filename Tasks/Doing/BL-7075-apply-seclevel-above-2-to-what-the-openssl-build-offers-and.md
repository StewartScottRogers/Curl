---
id: BL-7075
title: Apply @SECLEVEL above 2 to what the OpenSSL build offers, and accept it after an IANA suite name
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7075 — Apply @SECLEVEL above 2 to what the OpenSSL build offers, and accept it after an IANA suite name

## Goal

`--ciphers` with `@SECLEVEL` behaves as in curl 8.24.0 at every level.

## Context

Left over from BL-6975 (ADR-1684). Levels above 2 should also restrict the suites, groups and signature algorithms offered: at level 4, P-256 and Ed25519 leaves give exit 60 where curl gives 35. An IANA suite name followed by `@SECLEVEL=` exits 59; curl accepts it.

## Acceptance criteria

- [ ] Both cases give curl 8.24.0's exit code, pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 57b1fbe5 c271975f efc6e1b7.
