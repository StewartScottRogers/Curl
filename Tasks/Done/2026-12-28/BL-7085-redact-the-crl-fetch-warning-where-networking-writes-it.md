---
id: BL-7085
title: Redact the CRL fetch warning where Networking writes it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-22
completed: 2026-12-28
---
# BL-7085 — Redact the CRL fetch warning where Networking writes it

## Goal

The CRL fetch warning carries no credential from its URL, whichever sink receives it.

## Context

Reported by the lane that fixed BL-6994 (ADR-1689): only the log sink redacts this line today.

## Acceptance criteria

- [x] A Networking unit test shows a credential in the CRL URL never reaches the warning text.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- The warning is redacted where it is written: user, password and credential parameters, in the address and in the reason.

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 38afafd2 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
