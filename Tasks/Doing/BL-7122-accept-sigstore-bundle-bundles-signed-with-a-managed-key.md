---
id: BL-7122
title: Accept --sigstore-bundle bundles signed with a managed key
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreExtension.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreBundle.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7122 — Accept --sigstore-bundle bundles signed with a managed key

## Goal

A bundle signed with a self-managed key verifies against a public key the user names.

## Context

Found in BL-7081. Measured: the valid sigstore-conformance (commit c1624868) bundles `managed-key-happy-path`, `managed-key-happy-path-ecdsa-p384` and `managed-key-and-trusted-root` are refused as unreadable (exit 26). Such a bundle has `verificationMaterial.publicKey` (a hint) in place of a certificate, and the key comes from the user, as with `cosign verify-blob --key`; ADR-1101 left it out. It needs a new option, so `--sigstore-identity` and the Fulcio roots are then not needed.

## Acceptance criteria

- [ ] Tests accept the three valid bundles with their `key.pub` and refuse `managed-key-wrong-key_fail`, `managed-key-no-key_fail` and `managed-key-timestamp-payload-mismatch_fail`.
- [ ] The option help and `--ai-help` state what is checked.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b912a2e6 3e40fe86 c271975f efc6e1b7.
