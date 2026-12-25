---
id: BL-7061
title: Fix fitness findings EXT-262, EXT-263: plugin password dropped silently, and misleading Kafka and helper errors
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaClientFlow.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperExchange.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7061 — Fix fitness findings EXT-262, EXT-263: plugin password dropped silently, and misleading Kafka and helper errors

## Goal

Findings EXT-262, EXT-263 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-262: plugin protocol: a password from `-u` or netrc is dropped silently when the URL names a user

- **Severity / confidence:** Low, Confirmed.
- **Area / platform:** plugin protocol. Windows and Linux.
- **Set-up:** any helper `curl-proto-x` on PATH that logs its commands. `nrc` holds `machine h login nu password SECRET`.
- **Repro:** `curl -sS -u nu:SECRET x://nu@h/p` and `curl -sS --netrc-file nrc x://nu@h/p`
- **Expected:** help: "one with -u fails with exit 4, before the helper runs".
- **Actual:** exit 0. The helper runs with `get x://nu@h/p` and is never told that a password was given.
- **Likely source:** `HelperProtocolHandler.OptionRefusal`, the condition `context.Url.User is null`.
- **Acceptance check:** both commands exit 4 and the helper does not start.

### EXT-263: Misleading errors: refused Kafka tokens, malformed Kafka metadata, and early helper replies

- **Severity / confidence:** Low, Confirmed. Each has its own cause.
- **Refused Kafka OAUTHBEARER token** (Windows and Linux):
  - Set-up: a SASL_PLAINTEXT listener with OAUTHBEARER and the unsecured validator.
  - Repro: `curl -sS --oauth2-bearer garbage kafka://127.0.0.1:P/t -d x` (an expired token does the same).
  - Actual: `curl: (8) Kafka broker answered error 34 (UNNAMED) for topic t partition 0`.
  - Expected: exit 67, which the code's own comment promises when a broker "refuses the token".
  - Source: `KafkaClientFlow.AuthenticateBearerAsync` ignores the `{"status":"invalid_token"}` reply.
- **Negative port in Kafka metadata** (Windows and Linux, 2x each):
  - Set-up: a mock broker answers Metadata v4 with port -1493145194.
  - Repro: `curl -sS kafka://127.0.0.1:P/t`
  - Actual: `curl: (2) Port ('-1493145194') must be a non-negative value. (Parameter 'Port')` plus a second line of .NET text.
  - Expected: exit 8.
- **A helper answers before reading a large upload** (plugin protocol):
  - Set-up: a helper `curl-proto-x` that answers `error denied` without reading stdin.
  - Repro: `curl -sS -T 3MB.bin x://h/p`
  - Actual: `(56) Failure talking to curl-proto-x: The pipe has been ended.` (Windows) or `Broken pipe` (Linux).
  - Expected: the helper's own message.
  - Source: `HelperExchange.RunAsync` / `WriteUploadAsync`.
- **Acceptance check:** exits 67 and 8 for the two kafka cases, and the text `denied` for the helper case.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-262's acceptance check holds on the platforms it names.
- [x] EXT-263's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

All four reproduced by the new tests. Plugin: credentials the URL does not write are exit 4; a helper's error reply is reported when it stops reading the upload. Kafka: an OAUTHBEARER challenge is exit 67; a broker port out of range is exit 8 (KafkaMetadataResponse.cs, added to the change). Proved on Windows; no platform branch.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 42b36110 2c3914b5 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51285953545 passed on Windows, Linux and quality; macOS tests are skipped
