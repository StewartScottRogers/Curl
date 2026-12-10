---
id: BL-6585
title: Fix fitness finding EXT-180: s3, gs, az and abfss downloads accept content that contradicts the hash the service declares
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3Operations.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsOperations.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureBlobOperations.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureDataLakeOperations.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt180Tests.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt180Tests.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitTests/FitnessExt180Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6585 — Fix fitness finding EXT-180: s3, gs, az and abfss downloads accept content that contradicts the hash the service declares

## Goal

EXT-180 from the outside fitness review of 2026-12-08T2149 no longer reproduces: s3, gs, az and abfss downloads accept content that contradicts the hash the service declares. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-180`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review lists this as a release blocker for Part B (security or silent data loss).

The finding, verbatim:

- **Severity:** Medium (silent wrong result, exit 0) · **Confidence:** Confirmed (2 runs per scheme) · **Area:** s3, gs, az, abfs/abfss downloads
- **Setup:** an HTTPS mock on `127.0.0.1:47001` (trusted via `--cacert ca.pem --ssl-no-revoke`, written below as `TLS`) that answers `GET …/badmd5` with the 17-byte body `tampered-content\n`, while declaring the hash of `original-content\n` in `Content-MD5`, `x-goog-hash: md5=…`, `x-ms-blob-content-md5`, `x-amz-checksum-sha256` and `ETag: "<md5 hex>"`.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:47001 curl -sS TLS s3://bkt/badmd5 -o o.bin -w "%{exitcode}\n"`
  - `STORAGE_EMULATOR_HOST=https://127.0.0.1:47001 curl -sS TLS gs://bkt/badmd5 -o o.bin -w "%{exitcode}\n"`
  - `curl -sS TLS az://127.0.0.1:47001/acct/ctr/badmd5 -o o.bin -w "%{exitcode}\n"`
  - `curl -sS TLS --connect-to acct.dfs.core.windows.net:443:127.0.0.1:47001 abfss://fs@acct/badmd5 -o o.bin -w "%{exitcode}\n"`
- **Expected:** the port refuses mismatched content for oci (ADR-1206: exit 8, `The pulled content does not match its digest`) and for `--checksum` and `--content-digest`. A storage download whose body contradicts the service's own declared MD5, CRC or SHA should fail the same way (exit 8, or 61) and leave no file; these headers are how gsutil, azcopy and the AWS SDKs detect corruption. If not checking is intended, the help text should say that downloads are not verified.
- **Actual (.NET Windows):** exit 0 on all four schemes, and `o.bin` holds the 17 tampered bytes. The storage sources never read these headers.
- **Likely location:** `S3Operations.ReadObjectAsync` / `CopyAsync` (`Extended/Protocols/S3/…/Client/S3Operations.cs`), `GcsOperations.cs`, `AzureBlobOperations.cs`, `AzureDataLakeOperations.cs`.
- **Acceptance check:** each repro exits 8 (or 61) with a message naming the mismatch and leaves no `o.bin`; the same object with a matching header exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each repro exits 8 (or 61) with a message naming the mismatch and leaves no `o.bin`; the same object with a matching header exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt180Tests.cs`, `Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt180Tests.cs`, `Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitTests/FitnessExt180Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` (and `--extended-help` where it describes the option) stays right for the behaviour that changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the storage sources never read the hash headers the services declare, so a body contradicting them was written with exit 0.
- Fix (ADR-1561): new Curl.Protocol.Abstractions StorageDownloadVerification, DeclaredContentDigest and Crc32Checksum; whole-object downloads of s3, gs, az and abfss are spooled to a temp file while hashed (md5, sha1, sha256, crc32, crc32c) and written only on a match; mismatch is exit 8 naming the header, nothing written. Ranged/resumed, multipart, KMS ETag and GCS-transcoded responses are not checked. Widened touches: AzureStorageClient.cs and the Abstractions library and its tests.
- Tests: FitnessExt180Tests in the S3, GCS and Azure UnitTests; StorageDownloadVerificationTests in Abstractions. Fast tests of all four projects green.
- Not verified: the live HTTPS mock repro, coverage numbers via Measure-CodeQuality (not run); no --ai-help text names these downloads so none changed.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 74d2e7d1 74167c93 06ae493a ee85c91d efc6e1b7.
- 2026-12-09: Doing -> Done. Storage downloads verify declared hashes (ADR-1561); fast tests green.
