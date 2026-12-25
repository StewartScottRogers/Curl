---
id: BL-7121
title: Verify the certificate transparency timestamp in --sigstore-bundle's signing certificate
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore, Extended/Features/CertificateTransparency, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/CertificateTransparency]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7121 — Verify the certificate transparency timestamp in --sigstore-bundle's signing certificate

## Goal

A bundle whose signing certificate has no signed certificate timestamp (SCT) by a certificate transparency log of the trusted root is refused with exit 60.

## Context

Found in BL-7081. Measured: sigstore-conformance (commit c1624868) `test/assets/bundle-verify/invalid-ct-key_fail`, whose trusted root has the wrong certificate transparency key, is accepted by the library. Read: the Sigstore client specification section 4.3 says a verifier MUST extract the SCT embedded in the leaf certificate and verify it as RFC 6962 section 3.2 does; `trusted_root.json` lists the keys in `ctlogs`, which `SigstoreTrustedRoot` does not read. `--sigstore-root` alone gives no such key, so the task decides what applies then. ADR-1758 lists this as left out.

## Acceptance criteria

- [x] Tests refuse `invalid-ct-key_fail`, a certificate without an SCT, and one whose SCT is by an unknown log, and accept `bundle-with-sct-with-extensions` and the genuine bundles in `Samples`.
- [x] The option help and `--ai-help` state what is checked.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in session lane 4 (ADR-1770). Cause: `SigstoreTrustedRoot` never read `ctlogs`, so no signed certificate timestamp (SCT) was looked at. The SCT code of `--require-sct` moved to `Curl.Extension.Abstractions` (`CertificateTransparency/`), because extensions may not reference each other, and both use it now. A certificate without an SCT by a trusted log fails with exit 60; it passes only when the trusted root lists no certificate transparency log and it carries none. With `--sigstore-root` alone the keys of the public instance's two logs, built in, apply.

Measured with sigstore-conformance c1624868: 76 of its 80 bundles are judged right (75 before); the other four are BL-7125 and BL-7122. Seen failing first: 7 tests with the check switched off. The fast tests of Sigstore (290), CertificateTransparency (28), Abstractions (262), Conformance.Extended, Composition and Console pass on Windows; the solution-wide build and tests were not run here. Two missing final newlines left by BL-6413 in `Curl.Extension.Abstractions` are fixed too, for the format check.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 81b5b20f 3e40fe86 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51258512249 passed on Windows, Linux and quality; macOS tests are skipped
