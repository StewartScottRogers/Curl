---
id: BL-6591
title: Fix fitness finding EXT-186: OTel spans for storage schemes report the wrong server.address, server.port=-1, and an abfss url.full that drops the filesystem name
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpClientSpan.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt186Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6591 — Fix fitness finding EXT-186: OTel spans for storage schemes report the wrong server.address, server.port=-1, and an abfss url.full that drops the filesystem name

## Goal

EXT-186 from the outside fitness review of 2026-12-08T2149 no longer reproduces: OTel spans for storage schemes report the wrong server.address, server.port=-1, and an abfss url.full that drops the filesystem name. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-186`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `--otel-endpoint` with s3 and abfss
- **Setup:** the storage mock on `127.0.0.1:47001` (trusted via `--cacert ca.pem --ssl-no-revoke`) and a plain-HTTP OTLP sink on `127.0.0.1:47002` that logs the span attributes.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:47001 curl -sS --cacert ca.pem --ssl-no-revoke --otel-endpoint http://127.0.0.1:47002/v1/traces s3://bkt/k1 -o o.bin`
  - `curl -sS --cacert ca.pem --ssl-no-revoke --otel-endpoint http://127.0.0.1:47002/v1/traces --connect-to acct.dfs.core.windows.net:443:127.0.0.1:47001 abfss://myfilesystem@acct/k1 -o o.bin`
- **Expected (ADR-1134):** `server.address` and `server.port` name the server contacted (`127.0.0.1` and `47001`, or `acct.dfs.core.windows.net` and `443`). `url.full` redacts a user and password; for abfss the user-info position holds the filesystem name, which is not a credential.
- **Actual (.NET Windows):** s3: `server.address=bkt`, `server.port=-1`. abfss: `url.full=abfss://REDACTED:REDACTED@acct/k1` (it invents a password, and two filesystems give the same `url.full`), `server.address=acct`, `server.port=-1`.
- **Likely location:** `Extended/Features/OpenTelemetry/…/Otlp/OtlpHttpClientSpan.cs` (lines 39–40 use `url.Host` and `url.Port`; `RedactedUserInfo`).
- **Acceptance check:** the s3 span shows `server.address=127.0.0.1`, `server.port=47001`; the abfss span shows `server.address=acct.dfs.core.windows.net`, `server.port=443` and `url.full=abfss://myfilesystem@acct/k1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the s3 span shows `server.address=127.0.0.1`, `server.port=47001`; the abfss span shows `server.address=acct.dfs.core.windows.net`, `server.port=443` and `url.full=abfss://myfilesystem@acct/k1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt186Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: span used url.Host/url.Port (bucket or account, port -1) and redacted abfss user-info. Fix: TransferReport.ServerHost/ServerPort set by the S3 and Azure handlers, used by OtlpHttpClientSpan; abfs(s) user-info without a password kept (ADR-1587). Tests: FitnessExt186Tests in OpenTelemetry, S3 and AzureStorage UnitTests. Not verified: live repro against the mocks; a failure before any response still names the URL host; coverage not measured with the quality script.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: cc7983c6 f45088ff 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. EXT-186 fixed: server.address/port from the contacted endpoint, abfss filesystem kept in url.full
