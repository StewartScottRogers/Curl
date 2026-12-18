---
id: BL-6901
title: Re-fix fitness finding EXT-205: --log-file still writes key, code and Access-Token query values in the redirect lines
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CredentialQueryRedactor.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpClientSpan.cs]
requirement: none
created: 2026-12-18
completed:
---
# BL-6901 — Re-fix fitness finding EXT-205: --log-file still writes key, code and Access-Token query values in the redirect lines

## Goal

EXT-205 no longer reproduces: the log redacts key, code, access_token and Access-Token (separator and case variants) in the Location and following-redirect lines, from one shared list.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Low severity as filed, a security blocker for release. EARLIER TASK: BL-6703 (Tasks/Done/2026-12-11/) fixed this finding for the 2026-12-10T2143 review, but its fix did not hold: the new review finds it PARTLY FIXED. CredentialQueryRedactor covers only six names (access_token, token, secret, api_key, client_secret, sig) and no separator or case variants; OtlpHttpClientSpan.CredentialQueryKeys covers key, code and the variants. Share one list.

The finding(s), verbatim:

### EXT-205 (PARTLY FIXED): `--log-file` still writes `key=`, `code=` and `Access-Token=` query values in the redirect lines

- **Severity:** Low (credential leak into a log file) · **Confidence:** Confirmed · **Area:** `--log-file`, `--log-level` · **Platform:** Windows, Linux
- **Server:** an HTTP server whose `/redir?to=<path>` answers 302 with `Location: <path>`.
- **Repro:** `curl --log-level verbose --log-file L.log -L "http://127.0.0.1:P/redir?to=/k9%3Fkey%3DKEYSECRET%26code%3DCODESECRET%26access_token%3DATSECRET%26Access-Token%3DD"`, then `grep -n SECRET L.log`.
- **Expected:** the log hides credential query values, as the EXT-205 fix does for `access_token`, `token`, `secret`, `api_key`, `client_secret` and `sig`, and as the port's own OTel redaction list (`OtlpHttpClientSpan.cs`) does for `key`, `code` and separator and case variants.
- **Actual:** `access_token` is `REDACTED`, but `key=KEYSECRET`, `code=CODESECRET` and `Access-Token=D` appear in clear in both the `Location:` line and the `following 302 to …` line.
- **Likely location:** `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CredentialQueryRedactor.cs`: its list has no `key` or `code` and matches no separator variants. Share one list with `OtlpHttpClientSpan.cs`.
- **Acceptance check:** `grep SECRET L.log` prints nothing, and `Access-Token=` shows `REDACTED`, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [ ] The acceptance check of EXT-205 holds on the platforms the finding names.
- [ ] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 070a6f73 67289245 06ae493a c271975f efc6e1b7.
