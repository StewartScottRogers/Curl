---
id: BL-6703
title: Fix fitness finding EXT-205: --log-file writes credential query values in the redirect lines
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectDiagnosticLog.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpExchangeLog.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6703 â€” Fix fitness finding EXT-205: --log-file writes credential query values in the redirect lines

## Goal

EXT-205 from the outside fitness review of 2026-12-10T2143 no longer reproduces: --log-file writes credential query values in the redirect lines. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows ×2, Linux ×1) · **Area:** `--log-level`, `--log-file`
- **Security:** leaks credentials to the log file.
- **Repro:** any server that answers `/redir?to=X` with `302`, `Location: X`:
  `curl -sS --log-level verbose --log-file L7.log -L "http://127.0.0.1:27012/redir?to=/k9%3Faccess_token%3DREL_AT_SECRET" -o o.bin`, then `grep SECRET L7.log`.
- **Expected:** ADR-0222 decision 7: a credential is never logged. The request line already leaves out the query (`[http] GET /k1 sent` for `/k1?access_token=…`), and ADR-1595 redacts `access_token`, `client_secret`, `api_key` and similar in `url.full`. The redirect lines should redact them too (or leave out the query).
- **Actual:** `[verbose] [http] header received Location: /k9?access_token=REL_AT_SECRET` and `[info] [redirect] following 302 to https://127.0.0.1:27011/k9?access_token=REL_AT_SECRET, method kept`; a `token=REDIRQSECRET` value is shown too. User info is redacted (`https://REDACTED:REDACTED@…`).
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectDiagnosticLog.cs` and the `Location` value in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpExchangeLog.cs`; reuse `OtlpHttpClientSpan.CredentialQueryKeys`.
- **Acceptance check:** `grep SECRET L7.log` prints nothing, and both lines show `access_token=REDACTED`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Added CredentialQueryRedactor (Curl.Protocol.Abstractions), used by RedirectDiagnosticLog and by HttpExchangeLog's URL header lines (ADR-1617). Quality gate: Measure-CodeQuality.ps1 was NOT run to completion (coordinator ordered the narrower check); instead each changed library's own .UnitTests project ran with Cobertura coverage and every added or changed member shows 100% line and branch coverage; CA1502 passes in the build. Also ran Engine and Console fast tests: green.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. Credential query values are redacted in redirect and URL-header log lines (ADR-1617).
