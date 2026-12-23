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
completed:
---
# BL-7081 — Verify Rekor inclusion proofs and checkpoints in --sigstore-bundle

## Goal

A bundle whose inclusion proof or checkpoint is wrong is refused with exit 60.

## Context

Left over from BL-6993 (ADR-1696). Five deliberately broken bundles of the public sigstore-conformance suite are still accepted (bad key hint, wrong root hash, invalid checkpoint signature, invalid inclusion proof, corrupted hash). The option help says proofs are not checked.

## Acceptance criteria

- [ ] Tests refuse each of the five kinds, and the genuine bundles in `Samples` still verify.
- [ ] The option help and `--ai-help` state what is checked.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c0c53b50 3e40fe86 c271975f efc6e1b7.
