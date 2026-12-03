---
id: BL-6242
title: Fix fitness finding EXT-135: -d, --data-binary, -F and --json are silently ignored on s3, gs, az, abfs/abfss and oci: a plain GET is sent and nothing is uploaded
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsRequestMethod.cs, Curl.Extended.Protocol.S3.UnitLibrary/Client/S3RequestMethod.cs, Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageRequestMethod.cs, Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciRegistryRequestMethod.cs, Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/GcsRequestBodyOptionRefusalTests.cs, Curl.Extended.Protocol.S3.UnitTests/S3RequestBodyOptionRefusalTests.cs, Curl.Extended.Protocol.AzureStorage.UnitTests/AzureStorageRequestBodyOptionRefusalTests.cs, Curl.Extended.Protocol.OciRegistry.UnitTests/OciRegistryRequestBodyOptionRefusalTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6242 — Fix fitness finding EXT-135: -d, --data-binary, -F and --json are silently ignored on s3, gs, az, abfs/abfss and oci: a plain GET is sent and nothing is uploaded

## Goal

EXT-135 from the outside fitness review of 2026-12-02T1448 no longer reproduces: -d, --data-binary, -F and --json are silently ignored on s3, gs, az, abfs/abfss and oci: a plain GET is sent and nothing is uploaded. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent non-upload) · **Confidence:** Confirmed · **Area:** extended protocols s3, gs, az, abfs/abfss, oci, both platforms.
- **Mock server:** the HTTPS logger on `127.0.0.1:47010` from EXT-134; `up.txt` any small file.
- **Repro:**
  - `curl -sS -k --connect-to ::127.0.0.1:47010 --oauth2-bearer T -d data s3://bkt/obj -o /dev/null -w "%{exitcode}\n"`
  - the same with `--data-binary @up.txt gs://bkt/obj`, `-d x az://acct/ctr/b`, `--data-binary @up.txt abfss://fs@acct/x`, `-F f=@up.txt s3://bkt/obj`, `--json '{}' gs://bkt/obj`, and `-d x` on an `oci://` URL
- **Expected:** the port's own rule for these schemes refuses methods it cannot honour: `-X POST` and `-I` already exit 4 with a message pointing to `-T`. Request-body options should be refused the same way (or uploaded), never ignored.
- **Actual (.NET):** each sends a plain GET (logged by the mock) and exits 0; the data is not uploaded.
- **Likely location:** `GcsRequestMethod.RefusalOf` and the S3 / Azure / OCI equivalents check `-X` and `-I` but not `PostData` / form / JSON.
- **Acceptance check:** `curl -d data s3://bkt/obj` exits 4 with a message naming `-T`, and the mock logs no request; the same for each scheme and option listed.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] `curl -d data s3://bkt/obj` exits 4 with a message naming `-T`, and the mock logs no request; the same for each scheme and option listed.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/GcsRequestBodyOptionRefusalTests.cs`, `Curl.Extended.Protocol.S3.UnitTests/S3RequestBodyOptionRefusalTests.cs`, `Curl.Extended.Protocol.AzureStorage.UnitTests/AzureStorageRequestBodyOptionRefusalTests.cs`, `Curl.Extended.Protocol.OciRegistry.UnitTests/OciRegistryRequestBodyOptionRefusalTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 213efd1b 93a180ca 06ae493a 1e5edaba efc6e1b7.
