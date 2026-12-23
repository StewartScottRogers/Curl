---
id: BL-7059
title: Fix fitness findings EXT-252, EXT-253: s3 uploads over 78 GiB, and --max-filesize on the storage schemes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3Operations.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3ProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageProtocolHandler.cs, Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistryProtocolHandler.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/WholeResultTransfer.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsOperations.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageClient.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7059 — Fix fitness findings EXT-252, EXT-253: s3 uploads over 78 GiB, and --max-filesize on the storage schemes

## Goal

Findings EXT-252, EXT-253 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-252: s3 uploads above 78.1 GiB fail only after sending 78 GiB

- **Severity / confidence:** Low, Confirmed twice on Linux with a mock enforcing S3's 10,000-part limit; the code is shared with Windows.
- Repro: `truncate -s 83886080001 big; curl -u a:b -T big s3://b/k`.
- Expected: a part size that fits a known length, as Azure does (ADR-1213), or a refusal up front.
- Actual: 10,000 parts are sent, then exit 22 `InvalidArgument: Part number must be an integer between 1 and 10000`. The parts stay on the server, because no abort is sent (documented).
- Source: `S3Operations.UploadAsync`, fixed 8 MiB `partSize`.
- Acceptance: part numbers stay at 10000 or below and the upload completes.

### EXT-253: `--max-filesize` is ignored by s3, gs, az, abfs and oci

- **Severity / confidence:** Low, Confirmed.
- Repro: `curl --max-filesize 2 s3://b/k -o o` on a longer object.
- Expected: exit 63, as over http, or a refusal with exit 4.
- Actual: the whole object is written, exit 0.
- Source: the storage protocol handlers.
- Acceptance: exit 63.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-252's acceptance check holds on the platforms it names.
- [x] EXT-253's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Both reproduced. s3 sent fixed 8 MiB parts with no count; no storage handler read --max-filesize. A known length now picks the part size (unknown length stops before part 10,001), and s3, gs, az, abfs and oci hold to --max-filesize through WholeResultTransfer (ADR-1775). The large upload is proved by arithmetic and 80,001 bytes in 8 byte parts. Also changed, outside touches: S3Operations' siblings GcsOperations, AzureStorageClient and Protocol.Abstractions/WholeResultTransfer.cs.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b83e5218 b5cbb10e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51278927705 passed on Windows, Linux and quality; macOS tests are skipped
