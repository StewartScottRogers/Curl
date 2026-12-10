---
id: BL-6674
title: Re-fix fitness finding EXT-186: OTel spans for gs report server.address=bkt and server.port=-1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitLibrary/Client/GcsProtocolHandler.cs, Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitLibrary/Client/S3ProtocolHandler.cs, Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt186Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6674 â€” Re-fix fitness finding EXT-186: OTel spans for gs report server.address=bkt and server.port=-1

## Goal

EXT-186 from the outside fitness review of 2026-12-10T1200 still reproduces in part (PARTLY FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: OTel spans for gs report server.address=bkt and server.port=-1. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-186`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `EXT-186` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 1 run, Linux 2) · **Area:** `--otel-endpoint` with `gs` · **Platforms:** Windows, Linux
- **Fixed part:** s3 (`server.address=127.0.0.1`, `server.port=<port>`), abfss (`url.full=abfss://myfilesystem@acct/k1`, `server.address=acct.dfs.core.windows.net`, `server.port=443`), az and oci are correct.
- **Repro:** with a plain-HTTP OTLP sink on `127.0.0.1:27012` and a gs mock on `https://127.0.0.1:27011`: `STORAGE_EMULATOR_HOST=https://127.0.0.1:27011 curl -sS --cacert ca.pem --otel-endpoint http://127.0.0.1:27012/v1/traces gs://bkt/k1 -o o.bin`
- **Expected** (ADR-1587): `server.address=127.0.0.1`, `server.port=27011` (or `storage.googleapis.com` / `443` without an emulator).
- **Actual:** `server.address=bkt`, `server.port=-1`.
- **Likely location:** `GcsProtocolHandler.cs` never calls the head reporter's `ReportServer(host, port)` (S3 does at `S3ProtocolHandler.cs:45`), so `OtlpHttpClientSpan.ServerHostOf` falls back to the URL host.
- **Acceptance check:** the gs span shows `server.address=127.0.0.1` and `server.port=27011`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the gs span shows `server.address=127.0.0.1` and `server.port=27011`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/GoogleCloudStorage/Curl.Extended.Protocol.GoogleCloudStorage.UnitTests/FitnessExt186Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: GcsHttpHeadReporter had no ReportServer and GcsProtocolHandler never reported the endpoint, so the OTel span fell back to the URL host (bkt) and port -1. Fix: added ReportServer(host, port) to GcsHttpHeadReporter, put ServerHost/ServerPort in its report, and GcsProtocolHandler calls it with the resolved endpoint (emulator or storage.googleapis.com:443), as S3 does. Test: FitnessExt186Tests (emulator and no-emulator).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1cb54925 d8174987 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. gs reports the endpoint host and port to OTel spans
