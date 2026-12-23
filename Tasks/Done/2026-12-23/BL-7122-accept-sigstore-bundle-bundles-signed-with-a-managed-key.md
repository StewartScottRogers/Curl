---
id: BL-7122
title: Accept --sigstore-bundle bundles signed with a managed key
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionOptionCatalogue.cs, Hosts/Mcp/Curl.Mcp.UnitLibrary/McpExtensionOptionPathTable.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7122 — Accept --sigstore-bundle bundles signed with a managed key

## Goal

A bundle signed with a self-managed key verifies against a public key the user names.

## Context

Found in BL-7081. Measured: the valid sigstore-conformance (commit c1624868) bundles `managed-key-happy-path`, `managed-key-happy-path-ecdsa-p384` and `managed-key-and-trusted-root` are refused as unreadable (exit 26). Such a bundle has `verificationMaterial.publicKey` (a hint) in place of a certificate, and the key comes from the user, as with `cosign verify-blob --key`; ADR-1101 left it out. It needs a new option, so `--sigstore-identity` and the Fulcio roots are then not needed.

## Acceptance criteria

- [x] Tests accept the three valid bundles with their `key.pub` and refuse `managed-key-wrong-key_fail`, `managed-key-no-key_fail` and `managed-key-timestamp-payload-mismatch_fail`.
- [x] The option help and `--ai-help` state what is checked.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in session lane 4 (ADR-1772). The new option `--sigstore-key <pem-file>` names the public key that must have signed, as `cosign verify-blob --key` does. It takes the place of `--sigstore-identity`, `--sigstore-issuer` and `--sigstore-root` (exit 2 with any of them). Only the user's key is used: the bundle's hint is unauthenticated and not judged, a bundle with a hint and no `--sigstore-key` fails with exit 60, and every transparency log entry must name the user's key. `McpExtensionOptionPathTable` lists the option as a path.

`managed-key-wrong-key_fail` has a damaged key, not a point of the curve: on Windows it is unreadable (exit 26). A test with another good key pins the exit 60 answer.

Measured with sigstore-conformance c1624868: all 80 bundles are judged right (77 before). Seen failing first: 16 tests with the new checks switched off. The fast tests of Sigstore (332), Composition, Mcp, Conformance.Extended and Console pass on Windows; the solution-wide build and tests were not run here. RSA-PSS and Ed25519ph signatures are BL-7134.

Two `using` lines of `McpTransferOptions.cs`, out of order since BL-6611, are put right too, for the format check.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b912a2e6 3e40fe86 c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51272434169 passed on Windows, Linux and quality; macOS tests are skipped
