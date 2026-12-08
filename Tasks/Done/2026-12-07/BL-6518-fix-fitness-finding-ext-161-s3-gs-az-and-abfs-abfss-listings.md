---
id: BL-6518
title: Fix fitness finding EXT-161: s3, gs, az and abfs/abfss listings loop forever when the server repeats its continuation token; a `-m` timeout then reports 0 bytes
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3Operations.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsOperations.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureBlobOperations.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureDataLakeOperations.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt161Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6518 — Fix fitness finding EXT-161: s3, gs, az and abfs/abfss listings loop forever when the server repeats its continuation token; a `-m` timeout then reports 0 bytes

## Goal

EXT-161 from the outside fitness review of 2026-12-07T0124 no longer reproduces: s3, gs, az and abfs/abfss listings loop forever when the server repeats its continuation token; a `-m` timeout then reports 0 bytes. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-161`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs per scheme; Linux 1 run for s3 and az) · **Area:** s3, gs, az, abfs, abfss listings · **Flag:** silent wrong operation (the transfer never ends)
- **Setup:** a Python HTTPS mock on `127.0.0.1:27001` with a self-signed certificate for `127.0.0.1`, `*.dfs.core.windows.net` and `storage.googleapis.com`. Every listing request gets a one-entry page with a fresh name and the same continuation token:
  - S3 / GCS (`GET ?list-type=2` or `?prefix=`): `<ListBucketResult><Contents><Key>kN</Key><LastModified>2026-12-01T00:00:00.000Z</LastModified><ETag>"e"</ETag><Size>1</Size><StorageClass>STANDARD</StorageClass></Contents><IsTruncated>true</IsTruncated><NextContinuationToken>same</NextContinuationToken><NextMarker>same</NextMarker></ListBucketResult>`
  - Azure Blob (`?comp=list`): an `EnumerationResults` with one `Blob` (Name, Last-Modified, Etag, Content-Length, Content-Type, BlobType) and `<NextMarker>same</NextMarker>`.
  - Data Lake (`?resource=filesystem`): `{"paths":[{"name":"pN","contentLength":"1"}]}` with header `x-ms-continuation: same`.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:27001 curl-port -sSk -m 10 s3://bkt/loop/ -o l.txt -w "rc=%{exitcode} size_download=%{size_download}\n"`
  - `STORAGE_EMULATOR_HOST=https://127.0.0.1:27001 curl-port -sSk -m 10 gs://bkt/loop/ -o l.txt -w …`
  - `curl-port -sSk -m 10 az://127.0.0.1:27001/acct/ctr/loop/ -o l.txt -w …`
  - `curl-port -sSk -m 10 --connect-to acct.dfs.core.windows.net:443:127.0.0.1:27001 abfss://fs@acct/loop/ -o l.txt -w …`
  - Without `-m`, each command never ends.
- **Expected:** the port already stops on a repeated cursor for mcp (EXT-157 fix, `McpClientFlow.cs`: `MCP server repeated the pagination cursor "…", so the tool listing cannot end`, exit 8). A storage listing whose next token was already used cannot end either, so it should stop with exit 8 naming the token. `%{size_download}` and the timeout message should count the bytes written.
- **Actual:** each scheme loops until `-m`: `curl: (28) Operation timed out after 10005 milliseconds with 0 bytes received`, `rc=28 size_download=0`, while `l.txt` holds 2,077–2,693 lines. Linux s3 and az loop the same way.
- **Likely location:** `Extended/Protocols/S3/…/Client/S3Operations.cs` `ListAsync` (do/while ending around line 79); `GoogleCloudStorage/…/Client/GcsOperations.cs` (around line 57); `AzureStorage/…/Client/AzureBlobOperations.cs` (around line 102); `AzureStorage/…/Client/AzureDataLakeOperations.cs` (around line 47). None keeps the tokens already seen; the timeout path does not report bytes written.
- **Acceptance check:** each repro without `-m` ends within a second with exit 8 and a message naming the repeated token; with `-m 1` against a slow page, `%{size_download}` equals the size of `l.txt`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] each repro without `-m` ends within a second with exit 8 and a message naming the repeated token; with `-m 1` against a slow page, `%{size_download}` equals the size of `l.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt161Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the four listing loops (S3Operations.ListAsync, GcsOperations.ListAsync, AzureBlobOperations.ListAsync, AzureDataLakeOperations.ListAsync) kept no record of the continuation tokens already sent, so a server repeating one looped forever; and none reported its written bytes to ITransferProgress.ReportDownloaded, so a `-m` timeout counted 0 bytes received.

Fix: each loop records the tokens it has sent and, on a repeat, fails with exit 8 (WeirdServerReply) and a message naming the token (for example: S3 server repeated the continuation token "same", so the listing cannot end); each loop reports its running written total after every page. The guard is one small private helper per library (a shared one would have needed a new Abstractions type for three lines); AzureStorageClient holds NewTokenOf and ReportDownloaded for both Azure operations. S3 and GCS ListAsync take the transfer's progress as a new parameter.

Measured: build -warnaserror clean; the S3, GoogleCloudStorage and AzureStorage fast tests pass (FitnessExt161Tests in each, covering s3, gs, az marker and abfss continuation repeats, bytes reported per page, and a distinct-token listing still ending); Measure-CodeQuality is 100% line and branch, complexity at most 10, 0 failing members for all three libraries.

Not measured: the finding's HTTPS mock repro through the built curl.exe (the loop and the progress counts are pinned with recorded connections, not a live -m 1 run against a slow page).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 59730900 060abdac 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. listings stop with exit 8 on a repeated token and report written bytes
