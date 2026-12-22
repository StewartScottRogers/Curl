---
id: BL-6994
title: Re-fix fitness finding EXT-205: Some credential query names are still written in clear to `--log-file` redirect lines and otel `url.full`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CredentialQueryRedactor.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6994 — Re-fix fitness finding EXT-205: Some credential query names are still written in clear to `--log-file` redirect lines and otel `url.full`

## Goal

Finding EXT-205 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl. The review lists this as a security blocker, to be fixed before any release, so its priority is High whatever its severity.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The finding, verbatim:

### EXT-205 (PARTLY FIXED): Some credential query names are still written in clear to `--log-file` redirect lines and otel `url.full`

- **Severity / confidence:** Low, Confirmed. Area: log/otel redaction.
- Repro: a server answering 302 with `Location: http://127.0.0.1:P/x?access%5Ftoken=SECRET&private_token=SECRET&client_assertion=SECRET`, then `curl -sS -L --log-level verbose --log-file l.txt http://127.0.0.1:P/redir`.
- Expected (ADR-1617): "replaces the value of each credential query parameter".
- Actual: `SECRET` appears in `l.txt`. The names that leak are:
  - percent-encoded: `access%5Ftoken`, `ap%69key`
  - tokens and OAuth: `private_token`, `job_token`, `oauth_token`, `client_assertion`, `code_verifier`, `jwt`, `bearer`, `auth`
  - passwords and keys: `passwd`, `pwd`, `session`, `secret_key`, `subscription-key`, `x-functions-key`
  - `;token=`
- Source: `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CredentialQueryRedactor.cs`; it compares undecoded names with a fixed list.
- Acceptance: `grep SECRET l.txt` is empty, and so is the exported span.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-205's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in `CredentialQueryRedactor` (ADR-1689): names percent-decoded and matched by word, `;` and `#` parameters,
  nested encoded URLs; `DiagnosticLogWriter` redacts every line, so the WebSocket upgrade line (which leaked its
  query) is covered; `url.full`, span status, `--har` and `--record` use the same redactor. Fragment parameters are
  now redacted, which changes two `FitnessExt165Tests` rows.
- Repro with the built `curl.exe` on Windows: no `SECRET` in the `--log-file`, the HAR or the exported span.
  Not run on Linux; the code has no platform branch.
- Tests green: Abstractions 2102, Output 977, Har 49, OpenTelemetry 121, RecordReplay 70, Core 2221, Http 3293,
  Ws 459, Conformance.Extended 1740, Console 3838.
- Quality measured from the changed libraries' own tests (`-SkipTestRun`), not the full consumer run: 0 failing for
  Output, Har, OpenTelemetry and RecordReplay. Abstractions shows 17 members only its consumers cover, none in
  `CredentialQueryRedactor`.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: da17c814 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51099543565 (40e81d530a) passed build, fast tests and quality on Windows and the build and tests on Linux. GitHub had no macOS runner, so macOS is not yet run.
