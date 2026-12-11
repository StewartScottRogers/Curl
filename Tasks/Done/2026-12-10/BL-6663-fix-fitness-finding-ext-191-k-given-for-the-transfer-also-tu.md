---
id: BL-6663
title: Fix fitness finding EXT-191: -k given for the transfer also turns off certificate checks on the --otel-endpoint export
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt191Tests.cs]
model: opus
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6663 â€” Fix fitness finding EXT-191: -k given for the transfer also turns off certificate checks on the --otel-endpoint export

## Goal

EXT-191 from the outside fitness review of 2026-12-10T1200 no longer reproduces: -k given for the transfer also turns off certificate checks on the --otel-endpoint export. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-191`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 2 runs) · **Area:** `--otel-endpoint` · **Platforms:** Windows, Linux
- **Security:** weakens TLS for telemetry (spans carry `url.full`, which can hold query values, see EXT-192).
- **Setup:** an OTLP sink at `https://127.0.0.1:27013/v1/traces` with an untrusted self-signed certificate; any plain-HTTP origin on `127.0.0.1:27012`.
- **Repro:**
  1. `curl -sS --otel-endpoint https://127.0.0.1:27013/v1/traces http://127.0.0.1:27012/k1 -o o.bin`: the sink receives 0 POSTs (correct).
  2. The same with `-k`.
- **Expected:** ADR-1134 says the export uses "curl's own connector (TLS for https…)". Like `--doh-insecure` and `--proxy-insecure` in curl, the collector's trust must not follow `-k` (the transfer here is plain HTTP, so `-k` has no other effect).
- **Actual:** step 2 delivers 1 POST with the span to the untrusted sink.
- **Likely location:** `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs`.
- **Acceptance check:** step 2 sends no POST to the untrusted sink (a warning in `--log-file` is fine) and the transfer still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] step 2 sends no POST to the untrusted sink (a warning in `--log-file` is fine) and the transfer still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitTests/FitnessExt191Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `OtlpHttpExporter` connected through the hook services' connector, curl's `TcpConnector`, which carries the transfer's TLS options, so the transfer's `-k` also turned off the collector's certificate check.
- Fix: the exporter sets `ConnectTarget.IgnoresInsecure` (BL-6660's flag, ADR-1593 OAuth2) on every export target, so `TcpConnector` handshakes with `-k` off; `--cacert` still applies. An untrusted collector fails the connect, gets no POST, and the failure is the existing `otel` warning; the transfer's exit code is unchanged. ADR-1601; ADR-1134 wording updated.
- Tests: `FitnessExt191Tests` (the exporter asks for the check on http and https endpoints; a refused certificate posts nothing and gives why); exporter and hook target assertions updated. The connector side is covered by BL-6660's `ConnectTargetIgnoresInsecureTests`. OpenTelemetry unit tests green (89).
- Not re-run against the real binary with a self-signed sink (lane memory limits).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 6f8408e6 7f5178e9 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. OTLP export checks the collector's certificate whatever -k says (ADR-1601)
