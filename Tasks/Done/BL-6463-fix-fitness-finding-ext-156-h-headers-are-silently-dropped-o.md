---
id: BL-6463
title: Fix fitness finding EXT-156: `-H` headers are silently dropped on s3, gs, az, abfs/abfss and oci
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/AzureStorage, Extended/Protocols/GoogleCloudStorage, Extended/Protocols/S3, Extended/Protocols/OciRegistry]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6463 — Fix fitness finding EXT-156: `-H` headers are silently dropped on s3, gs, az, abfs/abfss and oci

## Goal

EXT-156 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `-H` headers are silently dropped on s3, gs, az, abfs/abfss and oci. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-156`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs) · **Area:** extended protocols s3, gs, az, abfs/abfss, oci
- **Mock:** the HTTPS request logger on `127.0.0.1:26011` from EXT-155.
- **Repro:**
  - `curl-port -sSk -H "X-Custom: 1" -H "x-ms-meta-k: v" az://127.0.0.1:26011/acct/ctr/h -o /dev/null -w "%{exitcode}\n"`
  - `curl-port -sSk -H "X-Custom: 1" --connect-to storage.googleapis.com:443:127.0.0.1:26011 gs://bkt/h -o /dev/null`
  - `AWS_ENDPOINT_URL=https://127.0.0.1:26011 curl-port -sSk -H "X-Custom: 1" s3://bkt/h -o /dev/null`
- **Expected:** consistent with how these schemes treat other options they cannot honour (`-X POST`, `-I`, `-d`, `-F`, `--json` exit 4 with a message): send the `-H` headers (as https does, and as `x-ms-meta-*` / `x-amz-*` users expect) or refuse `-H` with exit 4 naming it. The s3, gs, az and oci help texts say nothing either way.
- **Actual:** exit 0; the logged headers are only `Host`, `x-ms-version`, `x-ms-date` (az) or `host` (gs, s3); no `-H` value arrives.
- **Likely location:** the request builders in `Curl.Extended.Protocol.AzureStorage`, `.GoogleCloudStorage`, `.S3` and `.OciRegistry` never read `context.Http.Headers`; the refusal checks (`GcsRequestMethod.RefusalOf` and equivalents) do not cover `-H`.
- **Acceptance check:** for each scheme, `-H "X-Custom: 1"` either appears at the logger or the command exits 4 with a message naming `-H`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] for each scheme, `-H "X-Custom: 1"` either appears at the logger or the command exits 4 with a message naming `-H`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): the fixed library's own `.UnitTests` project (it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the four request builders never read `context.Http.Headers`, so `-H` was dropped. Chose the finding's second option: new `RequestHeaderOptionRefusal` (Curl.Protocol.Abstractions) refuses `-H` with exit 4 naming `-H`, called from the S3, GCS, Azure and OCI `*RequestMethod.RefusalOf` beside the existing body-option refusal, before any connect. Sending was not chosen because signed requests would need every header signed. Verified by unit tests only (no mock logger run, not real curl: extensions).

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 72a697c7 16b9eb36 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. -H refused with exit 4 naming -H on s3, gs, az, abfs, oci
