---
id: BL-6664
title: Fix fitness finding EXT-192: --log-file writes API-key header values, and --otel-endpoint exports access_token / client_secret query values
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpExchangeLog.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessExt192Tests.cs]
model: opus
requirement: none
created: 2026-12-10
completed:
---
# BL-6664 â€” Fix fitness finding EXT-192: --log-file writes API-key header values, and --otel-endpoint exports access_token / client_secret query values

## Goal

EXT-192 from the outside fitness review of 2026-12-10T1200 no longer reproduces: --log-file writes API-key header values, and --otel-endpoint exports access_token / client_secret query values. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-192`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** `--log-level`, `--log-file`, `--otel-endpoint` · **Platforms:** Windows, Linux
- **Security:** leaks credentials to a log file and to a telemetry collector.
- **Repro:**
  1. `curl -sS --cacert ca.pem --log-level verbose --log-file d.log -H "Authorization: Bearer A" -H "X-Api-Key: APIKEYSECRET3" -H "Ocp-Apim-Subscription-Key: OCPSECRET" -H "X-Auth-Token: XATSECRET" -H "Cookie: c=C" https://127.0.0.1:27011/k1 -o o.bin`, then `grep "header sent" d.log` (any HTTPS server trusted via `ca.pem`).
  2. With a plain-HTTP OTLP sink on `127.0.0.1:27012`: `curl -sS --cacert ca.pem --otel-endpoint http://127.0.0.1:27012/v1/traces "https://127.0.0.1:27011/k6?access_token=AT1SECRET&client_secret=CS1&sig=S"`, then look at the exported `url.full`.
- **Expected:** ADR-0222 decision 7: credentials are never logged ("A message may say a credential was sent, never what it was"). ADR-1571 already treats `X-Api-Key`, `Ocp-Apim-Subscription-Key`, `X-Auth-Token` and similar headers as credentials (cache keys). They should appear as `(value not logged)`, as `Authorization` and `Cookie` already do. The span's `url.full` should redact `access_token` (RFC 6750 §2.3), `client_secret` and `api_key` as it redacts signatures.
- **Actual:** the log has `header sent X-Api-Key: APIKEYSECRET3`, `header sent Ocp-Apim-Subscription-Key: OCPSECRET`, `header sent X-Auth-Token: XATSECRET` (Authorization and Cookie show `(value not logged)`); on Linux the log file is mode 0644. The span has `url.full=https://127.0.0.1:27011/k6?access_token=AT1SECRET&client_secret=CS1&sig=REDACTED`.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpExchangeLog.cs` (`SecretHeaders` holds only Authorization, Proxy-Authorization, Cookie, Set-Cookie; hide every header not on a known-safe list, mirroring ADR-1571's `UnkeyedHeaderFields`); `OtlpHttpClientSpan.SignatureQueryKeys` in `Extended/Features/OpenTelemetry/`.
- **Acceptance check:** the grep shows `(value not logged)` for the three API-key headers while `Host`, `User-Agent`, `Accept` are still shown; the span's `url.full` shows `access_token=REDACTED&client_secret=REDACTED`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the grep shows `(value not logged)` for the three API-key headers while `Host`, `User-Agent`, `Accept` are still shown; the span's `url.full` shows `access_token=REDACTED&client_secret=REDACTED`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessExt192Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1466b295 5c135956 06ae493a efc6e1b7.
