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
completed:
---
# BL-6541 — Report download progress from s3, gs, az and abfs object downloads so -m and %{size_download} count the bytes written

## Goal

An s3, gs, az, abfs or abfss object download stopped by `-m` reports the bytes already written in its timeout message and in `%{size_download}`, as every original protocol does.

## Context

BL-6518 (EXT-161) found that the storage listing loops never called `ITransferProgress.ReportDownloaded`, so a `-m` timeout said `0 bytes received` and `%{size_download}` was 0 while the output held thousands of lines; it fixed the listings. Its lane noted that the object downloads (`CopyAsync` in the same `Client` folders) report no progress either, so the same symptom very likely shows on a slow or large download. The SMB, Redis and Kafka handlers and today's listing fix show the pattern: report the running written total as the body is copied. Check oci (`Extended/Protocols/OciRegistry`) too, and the uploads (`ReportUploaded`, `%{size_upload}`), and widen `touches` if they share the gap.

## Acceptance criteria

- [ ] For s3, gs and az (blob and Data Lake), a download whose body arrives in several reads reports a rising `ReportDownloaded` total equal to the bytes written so far; a focused unit test per library (`FitnessDownloadProgressTests.cs` in each `.UnitTests` project) pins it.
- [ ] Notes record whether oci downloads and the storage uploads already report progress, and either fix them under this task (with tests) or name the task filed for them.
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the changed libraries, and `Measure-CodeQuality.ps1 -Library <name>` lists no failing member for each changed library.

## Notes
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 3baf47e5 cf4a332f b3e3210a ecaac91c.
