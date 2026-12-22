---
id: BL-6993
title: Fix fitness finding EXT-239: `--sigstore-bundle` trusts the bundle's unsigned `integratedTime`, so an expired signing certificate is accepted
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreBundle.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreVerification.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreTransferHook.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreExtension.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionOptionCatalogue.cs, Hosts/Mcp/Curl.Mcp.UnitLibrary/McpExtensionOptionPathTable.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6993 — Fix fitness finding EXT-239: `--sigstore-bundle` trusts the bundle's unsigned `integratedTime`, so an expired signing certificate is accepted

## Goal

Finding EXT-239 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-239: `--sigstore-bundle` trusts the bundle's unsigned `integratedTime`, so an expired signing certificate is accepted

- **Severity / confidence:** Medium (security weakening), Confirmed.
- Set-up: a self-made Fulcio-style CA; a leaf valid for 20 minutes 400 days ago; a bundle signed now with that old key, whose `tlogEntries` holds only `{"integratedTime":"<400 days ago>"}`.
- Repro: `curl --sigstore-bundle stolen.json --sigstore-root fulcio.pem --sigstore-identity dev@example.test --sigstore-issuer https://issuer.test http://127.0.0.1:P/evil` (I served the file with `file://`).
- Expected: refusal, or at least a warning. Help promises verification of "digest, signature, Fulcio certificate chain and signer identity" and does not say the time is unverified.
- Actual: `evil body`, exit 0, no warning. A leaked short-lived key therefore signs for ever. ADR-1101 lists log proofs as left out, but the user is never told.
- Source: `Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreBundle.cs` and `SigstoreVerification.cs`.
- Acceptance: an entry without a verifiable signed entry timestamp or inclusion proof fails with exit 60, or prints a warning and help says so.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-239's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced with the reviewer's set-up over `file://`: the build before the fix printed `evil body`, exit 0. Now exit 60,
  `--sigstore-bundle: the bundle does not prove when it was signed: ...`. ADR-1696.
- Stricter than the finding's acceptance text: an inclusion proof alone does not count, because it does not cover
  `integratedTime`.
- 31 `messageSignature` bundles and one DSSE bundle of sigstore-conformance (commit `c1624868`) run through the built `curl.exe`:
  v0.1, v0.2, v0.3 (both media types) with Rekor v1, and Rekor v2 with RFC 3161 timestamps, verify; every case about an
  unproven or wrong time is refused. Two valid SHA-384 bundles are refused, as before (ADR-1101); five broken inclusion
  proofs or checkpoints are accepted, as before (ADR-1696, "Still left out").
- `Curl.Extension.Sigstore.UnitTests`: 136 passed on Windows and on Linux (.NET SDK 10 container); not run on macOS.
  Library coverage from its own tests: 100% line, 100% branch, 0 failing members.
## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 21a8edcb be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51099543565 (40e81d530a) passed build, fast tests and quality on Windows and the build and tests on Linux. GitHub had no macOS runner, so macOS is not yet run.
