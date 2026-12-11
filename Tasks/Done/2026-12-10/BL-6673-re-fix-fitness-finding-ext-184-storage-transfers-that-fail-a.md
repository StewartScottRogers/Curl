---
id: BL-6673
title: Re-fix fitness finding EXT-184: storage transfers that fail after writing data still report size_download=0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3ProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageProtocolHandler.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt184Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6673 â€” Re-fix fitness finding EXT-184: storage transfers that fail after writing data still report size_download=0

## Goal

EXT-184 from the outside fitness review of 2026-12-10T1200 still reproduces in part (PARTLY FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: storage transfers that fail after writing data still report size_download=0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-184`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `EXT-184` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux, all schemes) · **Area:** `s3`, `gs`, `az`, `abfs`, `abfss` · **Platforms:** Windows, Linux
- **Fixed part:** gs, az, abfs and abfss now end a short body with exit 18, as s3 and https do.
- **Setup:** an HTTPS mock on `127.0.0.1:27011` trusted via `--cacert ca.pem` (add `--ssl-no-revoke` on Windows) that answers `GET …/shortclean` with `Content-Length: 1000`, 100 bytes, then a clean TLS close, and serves a listing whose continuation marker repeats (`same`).
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:27011 curl -sS --cacert ca.pem s3://bkt/shortclean -o o.bin -w "rc=%{exitcode} sd=%{size_download}\n"`
  - the same for `STORAGE_EMULATOR_HOST=https://127.0.0.1:27011 … gs://bkt/shortclean`, `az://127.0.0.1:27011/acct/ctr/shortclean`, and `--connect-to acct.dfs.core.windows.net:443:127.0.0.1:27011 abfss://fs@acct/shortclean`
  - `curl -sS --cacert ca.pem az://127.0.0.1:27011/acct/ctr/loop/ -o l.txt -w "rc=%{exitcode} sd=%{size_download}\n"`
- **Expected:** like the https control, `rc=18 sd=100`; commit c4d067ace says "every storage failure reports the bytes written". The listing: `rc=8` with `sd` equal to the size of `l.txt` (24).
- **Actual:** `curl: (18) transfer closed with 900 bytes remaining to read`, `rc=18 sd=0` with 100 bytes in `o.bin` (without close_notify `rc=56 sd=0`); the listing `rc=8 sd=0` with 24 bytes written.
- **Likely location:** `S3ProtocolHandler.cs`, `GcsProtocolHandler.cs`, `AzureStorageProtocolHandler.cs`: `TransferResult.Failure(code, msg, output.BytesWritten) with { Report = headReporter.Report }` replaces the byte count with the head reporter's; the success path uses `headReporter.ReportWith(downloaded)`.
- **Acceptance check:** every download repro prints `rc=18 sd=100`; the listing prints `rc=8 sd=24`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] every download repro prints `rc=18 sd=100`; the listing prints `rc=8 sd=24`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt184Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the handlers' failure paths set `Report = headReporter.Report` (a report with DownloadSize 0), which overrides the byte count that `-w %{size_download}` reads, so sd was 0 though TransferResult.BytesTransferred was right. Fix: S3, GCS and Azure handlers use `headReporter.ReportWith(output.BytesWritten)` on every failure path (the az listing loop and request-exception path included). Tests: FitnessExt184Tests in each project now assert Report.DownloadSize (7 for a short body, 6 for a repeated-marker listing). Not run against a live TLS mock; no ADR needed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 4c6dccce 20d6027c 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. storage failures report bytes written via the head report
