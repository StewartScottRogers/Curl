---
id: BL-6705
title: Fix fitness finding EXT-207: the OTel span's url.full keeps key=, token=, code=, secret= and Access-Token= query values
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpClientSpan.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6705 â€” Fix fitness finding EXT-207: the OTel span's url.full keeps key=, token=, code=, secret= and Access-Token= query values

## Goal

EXT-207 from the outside fitness review of 2026-12-10T2143 no longer reproduces: the OTel span's url.full keeps key=, token=, code=, secret= and Access-Token= query values. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows; same code path as the redaction confirmed on Linux) · **Area:** `--otel-endpoint`
- **Security:** leaks credentials to the telemetry collector.
- **Repro:** with a plain-HTTP OTLP sink on `127.0.0.1:27012` and an HTTPS server on `127.0.0.1:27011` trusted through `ca.pem`:
  `curl -sS --cacert ca.pem --otel-endpoint http://127.0.0.1:27012/v1/traces "https://127.0.0.1:27011/k1?ACCESS_TOKEN=U&Access-Token=D&code=C&key=K&token=T&secret=S"`
- **Expected:** ADR-1595 decision 3 redacts OAuth and API-key query values. Google APIs take their API key as `key=`, OAuth authorization codes arrive as `code=`, many APIs use `token=` or `secret=`: these should be `REDACTED` too, and the match should be case- and separator-insensitive.
- **Actual:** `url.full` = `…?ACCESS_TOKEN=REDACTED&Access-Token=D&code=C&key=K&token=T&secret=S`.
- **Likely location:** `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpClientSpan.cs`, `CredentialQueryKeys`.
- **Acceptance check:** the span's `url.full` shows `code`, `key`, `token`, `secret` and `Access-Token` as `REDACTED`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

CredentialQueryKeys now holds keys without '-' and '_'; RedactedParameter strips those before the case-insensitive lookup, and adds code, key, token and secret. Tests: FitnessExt207Tests. OTel and Conformance.Extended tests green; quality gate 0 failing.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. EXT-207 fixed: key match ignores case and -/_ separators; code, key, token, secret now redacted.
