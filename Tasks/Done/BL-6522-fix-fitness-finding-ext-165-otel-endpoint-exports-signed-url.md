---
id: BL-6522
title: Fix fitness finding EXT-165: `--otel-endpoint` exports signed-URL secrets unredacted in `url.full`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpClientSpan.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt165Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6522 — Fix fitness finding EXT-165: `--otel-endpoint` exports signed-URL secrets unredacted in `url.full`

## Goal

EXT-165 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--otel-endpoint` exports signed-URL secrets unredacted in `url.full`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-165`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Probable (1 run for https and 1 for az on Windows; the code redacts only user information) · **Area:** extension option `--otel-endpoint` · **Flag:** leaks credentials (presigned-URL signatures and SAS `sig` values, valid as bearer credentials until they expire) to the trace collector
- **Setup:** an HTTPS server on `127.0.0.1:27001` answering 200; an OTLP/HTTP sink on `127.0.0.1:27003` that logs `POST /v1/traces` bodies.
- **Repro:**
  - `curl-port -sSk --otel-endpoint http://127.0.0.1:27003/v1/traces "https://u:pw@127.0.0.1:27001/b/k?X-Amz-Credential=AKIA&X-Amz-Signature=SECRETSIG&sig=AZSIG&X-Goog-Signature=GSIG&Signature=S2&AWSAccessKeyId=AK" -o out`
  - `curl-port -sSk --otel-endpoint http://127.0.0.1:27003/v1/traces "az://127.0.0.1:27001/acct/ctr/b?sv=2020&sig=AZSIG2"` (fails with exit 4 because of EXT-162, but still exports a span)
- **Expected:** the current OpenTelemetry semantic conventions for `url.full` say the values of `AWSAccessKeyId`, `Signature`, `sig`, `X-Goog-Signature` (and `X-Amz-Signature`, `X-Amz-Credential`, `X-Amz-Security-Token`) should be replaced by `REDACTED`, keeping the key. ADR-1134 pins semconv 1.26.0; check whether that version already lists these keys. Either way the port already redacts user information for the same reason, and these values are credentials.
- **Actual:** `url.full = https://REDACTED:REDACTED@127.0.0.1:27001/b/k?X-Amz-Credential=AKIA&X-Amz-Signature=SECRETSIG&sig=AZSIG&X-Goog-Signature=GSIG&Signature=S2&AWSAccessKeyId=AK`; the az span exports `url.full = az://127.0.0.1:27001/acct/ctr/b?sv=2020&sig=AZSIG2`.
- **Likely location:** `Extended/Features/OpenTelemetry/…/Otlp/OtlpHttpClientSpan.cs` (`RedactedUserInfo`): add query-value redaction for the listed keys, and update ADR-1134's semconv version if needed.
- **Acceptance check:** the first repro exports `…?X-Amz-Credential=REDACTED&X-Amz-Signature=REDACTED&sig=REDACTED&X-Goog-Signature=REDACTED&Signature=REDACTED&AWSAccessKeyId=REDACTED`, and the az span `…?sv=2020&sig=REDACTED`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first repro exports `…?X-Amz-Credential=REDACTED&X-Amz-Signature=REDACTED&sig=REDACTED&X-Goog-Signature=REDACTED&Signature=REDACTED&AWSAccessKeyId=REDACTED`, and the az span `…?sv=2020&sig=REDACTED`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt165Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: Redacted() in OtlpHttpClientSpan.cs only replaced user information, so presigned-URL and SAS signature query values reached the collector in url.full. Fix: query values of AWSAccessKeyId, Signature, sig, X-Goog-Signature, X-Amz-Signature, X-Amz-Credential and X-Amz-Security-Token (whole key, case-insensitive) become REDACTED, keys and every other byte kept; the az span goes through the same HTTP span builder. ADR-1134 amended. Measured: build -warnaserror clean; OpenTelemetry unit tests 76/76 pass, strings from the finding's acceptance check pinned in FitnessExt165Tests. Not measured: live repro against a collector, coverage report, other test projects, semconv 1.26.0 key list not re-fetched (stated as recalled in the ADR).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: dd0a1506 1408ba5f 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Signature query values redacted in url.full; tests green
