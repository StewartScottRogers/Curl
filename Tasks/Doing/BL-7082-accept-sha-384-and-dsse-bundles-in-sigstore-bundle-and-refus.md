---
id: BL-7082
title: Accept SHA-384 and DSSE bundles in --sigstore-bundle, and refuse one that contains a root certificate
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreBundle.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7082 — Accept SHA-384 and DSSE bundles in --sigstore-bundle, and refuse one that contains a root certificate

## Goal

`--sigstore-bundle` handles the bundle forms the Sigstore client specification requires.

## Context

Left over from BL-6993 (ADR-1696): two valid P-384 bundles of the sigstore-conformance suite are refused, DSSE bundles are not supported, and a bundle that carries a root certificate is accepted although the specification forbids it.

## Acceptance criteria

- [ ] A test pins each of the three forms with the result the specification requires.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 5ffa0d8e c271975f efc6e1b7.
