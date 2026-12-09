---
id: BL-6589
title: Fix fitness finding EXT-184: storage transfers that fail after writing data report size_download=0, and gs, az and abfss use exit 8 for a short body where s3 and https use 18
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3ProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Http/GcsHttpBodyStream.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Client/AzureStorageProtocolHandler.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitLibrary/Http/AzureStorageHttpBodyStream.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt184Tests.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt184Tests.cs, Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitTests/FitnessExt184Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6589 — Fix fitness finding EXT-184: storage transfers that fail after writing data report size_download=0, and gs, az and abfss use exit 8 for a short body where s3 and https use 18

## Goal

EXT-184 from the outside fitness review of 2026-12-08T2149 no longer reproduces: storage transfers that fail after writing data report size_download=0, and gs, az and abfss use exit 8 for a short body where s3 and https use 18. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-184`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs per scheme) · **Area:** s3, gs, az, abfs/abfss
- **Setup:** an HTTPS mock on `127.0.0.1:47001` (trusted via `--cacert ca.pem --ssl-no-revoke`, written `TLS`) that answers `GET …/shortclean` with `Content-Length: 1000` and 100 bytes, then a clean TLS close; and a listing that repeats the continuation token `same`.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:47001 curl -sS TLS s3://bkt/shortclean -o o.bin -w "rc=%{exitcode} sd=%{size_download}\n"`
  - The same with `STORAGE_EMULATOR_HOST=… gs://bkt/shortclean`, `az://127.0.0.1:47001/acct/ctr/shortclean`, and `--connect-to acct.dfs.core.windows.net:443:127.0.0.1:47001 abfss://fs@acct/shortclean`.
  - `curl -sS TLS az://127.0.0.1:47001/acct/ctr/loop/ -o l.txt -w "rc=%{exitcode} sd=%{size_download}\n"`
  - Control: `curl -sS TLS https://127.0.0.1:47001/bkt/shortclean -o o.bin -w "rc=%{exitcode} sd=%{size_download}\n"` gives `curl: (18) end of response with 900 bytes missing`, `rc=18 sd=100`.
- **Expected:** like the port's https handling, every scheme exits 18 with `sd` equal to the bytes written. The commit that fixed EXT-161 ("listings stop with exit 8 on a repeated continuation token and report written bytes") promises the byte count on the listing's exit-8 path too.
- **Actual (.NET Windows):** s3: `(18) transfer closed with 900 bytes remaining to read`, `sd=0`; gs, az, abfss: `(8) The connection closed before the response body ended.`, `sd=0`; all four leave 100 bytes in `o.bin`. The repeated-token listing gives `rc=8 sd=0` with 6–8 bytes in `l.txt`.
- **Likely location:** `S3ProtocolHandler.cs`, `GcsProtocolHandler.cs`, `AzureStorageProtocolHandler.cs` build the failure result without the bytes already reported to `ITransferProgress`; `GcsHttpBodyStream.cs` and `AzureStorageHttpBodyStream.cs` throw WeirdServerReply where S3's stream uses PartialFile.
- **Acceptance check:** every download repro gives `rc=18 sd=100`, and the listing repro gives `rc=8` with `sd` equal to the size of `l.txt`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] every download repro gives `rc=18 sd=100`, and the listing repro gives `rc=8` with `sd` equal to the size of `l.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests/FitnessExt184Tests.cs`, `Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt184Tests.cs`, `Extended/Protocols/AzureStorage/Curl.Extended.Protocol.AzureStorage.UnitTests/FitnessExt184Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
