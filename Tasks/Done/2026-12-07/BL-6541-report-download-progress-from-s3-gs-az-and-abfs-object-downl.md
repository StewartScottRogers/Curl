---
id: BL-6541
title: Report download progress from s3, gs, az and abfs object downloads so -m and %{size_download} count the bytes written
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6518]
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6541 — Report download progress from s3, gs, az and abfs object downloads so -m and %{size_download} count the bytes written

## Goal

An s3, gs, az, abfs or abfss object download stopped by `-m` reports the bytes already written in its timeout message and in `%{size_download}`, as every original protocol does.

## Context

BL-6518 (EXT-161) found that the storage listing loops never called `ITransferProgress.ReportDownloaded`, so a `-m` timeout said `0 bytes received` and `%{size_download}` was 0 while the output held thousands of lines; it fixed the listings. Its lane noted that the object downloads (`CopyAsync` in the same `Client` folders) report no progress either, so the same symptom very likely shows on a slow or large download. The SMB, Redis and Kafka handlers and today's listing fix show the pattern: report the running written total as the body is copied. Check oci (`Extended/Protocols/OciRegistry`) too, and the uploads (`ReportUploaded`, `%{size_upload}`), and widen `touches` if they share the gap.

## Acceptance criteria

- [x] For s3, gs and az (blob and Data Lake), a download whose body arrives in several reads reports a rising `ReportDownloaded` total equal to the bytes written so far; a focused unit test per library (`FitnessDownloadProgressTests.cs` in each `.UnitTests` project) pins it.
- [x] Notes record whether oci downloads and the storage uploads already report progress, and either fix them under this task (with tests) or name the task filed for them.
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed libraries, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library.

## Notes
Cause: the object downloads copied the body with a CopyAsync that never called ITransferProgress.ReportDownloaded (S3Operations, GcsOperations, AzureStorageClient, used by az blob and abfs/abfss Data Lake), so -m said 0 bytes received and %{size_download} was 0 for a slow or large download. BL-6518 had fixed only the listings.

Fix: each CopyAsync reports its running written total after every read (S3 and GCS take the transfer's progress as a new parameter; Azure reports through AzureStorageClient.ReportDownloaded).

Oci and uploads: before this task none reported progress. Fixed here, not filed: oci pull reports the body length written, oci push reports the content length sent (the registry buffers whole bodies, so one report each); s3 reports sent bytes after the single PUT and after each multipart part; gs after its PUT (it buffers the whole upload); az reports after the single PUT and after each block, abfs after each appended block. S3Operations.UploadAsync, GcsOperations.UploadAsync and the DownloadAsync methods gained a progress parameter.

Measured: dotnet build Curl.slnx -warnaserror clean; fast tests green for S3 (209), GoogleCloudStorage (190), AzureStorage (286) and OciRegistry (254), including the new FitnessDownloadProgressTests in each (a 200000-byte body gives several rising reports ending at 200000; upload reports); Measure-CodeQuality -Library for the four libraries lists 0 failing members. Tests are platform-neutral.

Not measured: a live curl.exe -m run against a slow server; progress is pinned with recorded connections.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 3baf47e5 cf4a332f b3e3210a ecaac91c.
- 2026-12-07: Doing -> Done. s3, gs, az, abfs downloads, oci and storage uploads now report progress
