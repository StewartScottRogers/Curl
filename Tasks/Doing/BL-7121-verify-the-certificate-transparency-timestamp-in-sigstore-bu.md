---
id: BL-7121
title: Verify the certificate transparency timestamp in --sigstore-bundle's signing certificate
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreVerification.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreTrustedRoot.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7121 — Verify the certificate transparency timestamp in --sigstore-bundle's signing certificate

## Goal

A bundle whose signing certificate has no signed certificate timestamp (SCT) by a certificate transparency log of the trusted root is refused with exit 60.

## Context

Found in BL-7081. Measured: sigstore-conformance (commit c1624868) `test/assets/bundle-verify/invalid-ct-key_fail`, whose trusted root has the wrong certificate transparency key, is accepted by the library. Read: the Sigstore client specification section 4.3 says a verifier MUST extract the SCT embedded in the leaf certificate and verify it as RFC 6962 section 3.2 does; `trusted_root.json` lists the keys in `ctlogs`, which `SigstoreTrustedRoot` does not read. `--sigstore-root` alone gives no such key, so the task decides what applies then. ADR-1758 lists this as left out.

## Acceptance criteria

- [ ] Tests refuse `invalid-ct-key_fail`, a certificate without an SCT, and one whose SCT is by an unknown log, and accept `bundle-with-sct-with-extensions` and the genuine bundles in `Samples`.
- [ ] The option help and `--ai-help` state what is checked.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 81b5b20f 3e40fe86 c271975f efc6e1b7.
