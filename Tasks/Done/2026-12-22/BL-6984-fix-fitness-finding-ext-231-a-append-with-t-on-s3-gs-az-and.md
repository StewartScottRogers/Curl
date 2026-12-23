---
id: BL-6984
title: Fix fitness finding EXT-231: `-a/--append` with `-T` on s3, gs, az and abfs silently replaces the object
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/UnsentRequestOptionRefusal.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3RequestMethod.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsRequestMethod.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageRequestMethod.cs, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistryRequestMethod.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6984 — Fix fitness finding EXT-231: `-a/--append` with `-T` on s3, gs, az and abfs silently replaces the object

## Goal

Finding EXT-231 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-231: `-a/--append` with `-T` on s3, gs, az and abfs silently replaces the object

- **Severity / confidence:** High (data loss), Confirmed.
- Servers: versitygw, gcpemu, Azurite, floci-az.
- Repro: `curl -T old s3://b/log`; `curl -a -T new s3://b/log`; `curl s3://b/log`.
- Expected (ADR-1557): "An option a scheme cannot honour is refused, never silently ignored" (exit 4, as `-C`, `-z` and `-H` are).
- Actual: exit 0, and the object holds only `new`. The result is the same on `gs://`, `az://` and `abfs://`. oci was not tested.
- Source: `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/UnsentRequestOptionRefusal.cs` and each scheme's `*RequestMethod`.
- Acceptance: the second command exits 4 with a message and the object still holds `old`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-231's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: From BL-6990 (d4a57d8b16, ADR-1694), by reading only: these object stores have no plain append, so refuse `-a` with `-T` with exit 4 before connecting, using `context.Append` in `UnsentRequestOptionRefusal`.
- 2026-12-22: Reproduced by test (s3, gs, az, abfs, abfss, oci handlers took `-a -T` as a plain upload). Cause: nothing read `context.Append`. Fixed in `UnsentRequestOptionRefusal` (exit 4 before connecting, only with `-T`; ADR-1699); the four `*RequestMethod` files already chain it, so they are unchanged. Commit: `fix(extensions): BL-6984`. Proven with fake connectors, not against versitygw, gcpemu, Azurite or floci-az. `Measure-CodeQuality.ps1 -Library Curl.Protocol.Abstractions.UnitLibrary`: 0 failing members.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 0e422e71 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51153840884 (6589ce7658) passed build, fast tests and quality on Windows and build and tests on Linux. macOS is not yet run: no runner was free.
