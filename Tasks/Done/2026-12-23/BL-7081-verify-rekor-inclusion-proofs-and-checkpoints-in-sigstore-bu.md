---
id: BL-7081
title: Verify Rekor inclusion proofs and checkpoints in --sigstore-bundle
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreVerification.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7081 — Verify Rekor inclusion proofs and checkpoints in --sigstore-bundle

## Goal

A bundle whose inclusion proof or checkpoint is wrong is refused with exit 60.

## Context

Left over from BL-6993 (ADR-1696). Five deliberately broken bundles of the public sigstore-conformance suite are still accepted (bad key hint, wrong root hash, invalid checkpoint signature, invalid inclusion proof, corrupted hash). The option help says proofs are not checked.

## Acceptance criteria

- [x] Tests refuse each of the five kinds, and the genuine bundles in `Samples` still verify.
- [x] The option help and `--ai-help` state what is checked.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: `feat(sigstore): BL-7081 verify Rekor inclusion proofs and checkpoints`.
- Cause: only the signed entry timestamp was read; the inclusion proof and checkpoint were ignored, and an entry was not required. ADR-1758.
- Every entry must now be for the bundle's signature, with a good RFC 9162 path to the root of a checkpoint the named log signed (C2SP signed-note). A bundle without an entry is refused unless the trusted root lists no log.
- The five bundles were seen accepted before the fix, with `rekor2-no-inclusion-proof_fail` and five broken Rekor v2 checkpoints. After it, a scratch run over all 80 bundles of sigstore-conformance c1624868 gives the wanted answer for every `hashedrekord` bundle signed with P-256 and SHA-256 except `invalid-ct-key_fail` (the certificate's SCT, a follow-up task).

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c0c53b50 3e40fe86 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51253904162 passed on Windows, Linux and quality; macOS tests are skipped
