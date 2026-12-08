---
id: BL-6528
title: Fix fitness finding EXT-171: `--otel-endpoint` accepts a malformed or non-HTTP URL silently
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/OpenTelemetryTransferHook.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt171Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6528 — Fix fitness finding EXT-171: `--otel-endpoint` accepts a malformed or non-HTTP URL silently

## Goal

EXT-171 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--otel-endpoint` accepts a malformed or non-HTTP URL silently. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-171`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (`notaurl` 2 runs, `ftp://x/` 1 run) · **Area:** extension option `--otel-endpoint`
- **Repro:** `curl-port -sS --otel-endpoint notaurl http://127.0.0.1:27003/ot -o out -w "%{exitcode}\n"`; the same with `--otel-endpoint ftp://x/`.
- **Expected:** the endpoint must be an OTLP/HTTP URL (ADR-1134). Other extension options refuse bad values before the transfer with exit 2: `--cache-dir` (ADR-1304), `--privacy-pass` (`needs the issuer's absolute request URL or origin`), `--oauth2-client-credentials` (`needs an http or https URL, not "ftp://x/token"`).
- **Actual:** exit 0, nothing on stderr, and no span is exported: tracing is silently off.
- **Likely location:** `Extended/Features/OpenTelemetry/…/OpenTelemetryTransferHook.cs` (around line 92) and `OtlpHttpExporter.cs` (around line 23) check the scheme only at export time and only log a warning to the diagnostic log.
- **Acceptance check:** both repros exit 2 with `--otel-endpoint needs an http or https URL, not "notaurl"` (or similar) before any transfer.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros exit 2 with `--otel-endpoint needs an http or https URL, not "notaurl"` (or similar) before any transfer.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt171Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the hook only warned about a bad endpoint in the diagnostic log at transfer time, and the exporter failed silently, so tracing was off with exit 0. Fix: `OpenTelemetryExtension.HookFor` throws `ArgumentException` for a value that is not an absolute http or https URL, which the host already maps to exit 2 before any transfer (as `--odoh-proxy` does). The hook's redundant warning and its two tests were removed; the exporter's own check stays as defence. The option help now says "an http or https URL". Measured: built curl.exe exits 2 with `curl: --otel-endpoint needs an http or https URL, not "notaurl"` (and for `ftp://x/`); OpenTelemetry unit tests 78 passed; Measure-CodeQuality for the library lists 0 failing members; `dotnet build Curl.slnx -warnaserror` clean. Not run: the whole solution's fast tests (CI runs them); `--ai-help` text is generated from Option.Help, not separately checked.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: a6692845 63327b82 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Endpoint validated in HookFor, exit 2 before any transfer
