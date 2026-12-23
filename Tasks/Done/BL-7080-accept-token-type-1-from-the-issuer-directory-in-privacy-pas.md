---
id: BL-7080
title: Accept token type 1 from the issuer directory in --privacy-pass
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/PrivacyPass/Curl.Extension.PrivacyPass.UnitLibrary]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7080 — Accept token type 1 from the issuer directory in --privacy-pass

## Goal

A `--privacy-pass` challenge for token type 1 works when the issuer directory offers a type 1 key, or is refused with a message that says why.

## Context

Reported by the lane that fixed BL-6987 (ADR-1691), from reading the code: the issuer directory reader keeps only token type 2 keys, so a type 1 (privately verifiable) challenge with an issuer origin always fails. Judge it against RFC 9577 and RFC 9578.

## Acceptance criteria

- [x] A test pins the result of a type 1 challenge with an issuer directory that offers a type 1 key, and with one that does not.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: `fix(privacy-pass): BL-7080`. The directory reader kept only type 2 keys. It keeps types 1 and 2 with their type; with no key of the challenge's type the message says so (ADR-1119 amended).

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 05be348b c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51358501764 passed
