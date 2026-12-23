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
completed: 2026-12-22
---
# BL-7082 — Accept SHA-384 and DSSE bundles in --sigstore-bundle, and refuse one that contains a root certificate

## Goal

`--sigstore-bundle` handles the bundle forms the Sigstore client specification requires.

## Context

Left over from BL-6993 (ADR-1696): two valid P-384 bundles of the sigstore-conformance suite are refused, DSSE bundles are not supported, and a bundle that carries a root certificate is accepted although the specification forbids it.

## Acceptance criteria

- [x] A test pins each of the three forms with the result the specification requires.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: `feat(sigstore): BL-7082 verify P-384 and DSSE bundles, refuse a root certificate`. ADR-1759.
- Cause: only an ECDSA P-256 SHA-256 `messageSignature` was read, and certificates after the first were never looked at.
- The specification, by form: P-384 with SHA-384 verifies (algorithm registry); a DSSE envelope verifies when its in-toto statement names the download (client specification 4.4, 4.5); a root certificate must not be in a bundle (`sigstore_bundle.proto`), which sigstore-conformance wants refused.
- A scratch run over all 80 bundles of sigstore-conformance c1624868 gives the wanted answer for 75. The others are `invalid-ct-key_fail` (BL-7121), three valid managed-key bundles (BL-7122) and `intoto-tsa-timestamp-outside-cert-validity_fail` (BL-7125).

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 5ffa0d8e c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
