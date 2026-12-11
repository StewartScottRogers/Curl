---
id: BL-6704
title: Fix fitness finding EXT-206: Linux --har files and --record exchanges are created world-readable (644/755) and hold cookie and API-key values
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs, Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarDocument.cs, Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary/ExchangeDirectory.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6704 â€” Fix fitness finding EXT-206: Linux --har files and --record exchanges are created world-readable (644/755) and hold cookie and API-key values

## Goal

EXT-206 from the outside fitness review of 2026-12-10T2143 no longer reproduces: Linux --har files and --record exchanges are created world-readable (644/755) and hold cookie and API-key values. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Linux ×2) · **Area:** `--har`, `--record`
- **Security:** leaks credentials to other local users.
- **Repro (umask 022; a server whose `/setcookie` answers `Set-Cookie: sess=SETCOOKIESECRET` and `X-Session-Token: RESPTOKENSECRET`):**
  - `curl -sS --har h.har -H "X-Api-Key: HARAPIKEY" -b sid=HARCOOKIE http://127.0.0.1:27022/setcookie -o o.txt`
  - `curl -sS --record rec1 -H "X-Api-Key: RECAPIKEY" http://127.0.0.1:27022/setcookie -o o.txt`
  - `stat -c "%a %n" h.har rec1 rec1/*`
- **Expected:** consistent with `--log-file` (0600, ADR-1595 decision 4), the OAuth2 token cache (0600, ADR-1034) and `--cache-dir` (0700/0600, ADR-1594, "so the request lines it holds are unreadable to other local users"): `h.har` 600, `rec1` 700, each `*.exchange` 600.
- **Actual:** `644 h.har`, `755 rec1`, `644 rec1/<sha>.exchange`. `h.har` contains `HARAPIKEY`, `HARCOOKIE`, `SETCOOKIESECRET` and `RESPTOKENSECRET`; the exchange contains `SETCOOKIESECRET` and `RESPTOKENSECRET`.
- **Likely location:** `Extended/Features/Har/Curl.Extension.Har.UnitLibrary/HarTransferHook.cs` (or `HarDocument.cs`) and `Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary/ExchangeDirectory.cs`: use `UnixCreateMode` 0600/0700 as `RunDiagnosticLog.LogFileCreateMode` and `CacheDirectory` do.
- **Acceptance check:** the stat shows `600 h.har`, `700 rec1` and `600` for each exchange; Windows is unchanged.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

HAR file created 0600 (FileStreamOptions.UnixCreateMode, rewrite keeps existing file's mode); RecordReplay directory 0700 and exchange files 0600, same pattern as CacheDirectory (ADR-1594). Windows unchanged. No new ADR: follows ADR-1595/1594. Tests pinned per platform with OSCondition; owner-only branch covered on Windows via injection. Gates: 0 failing members for both libraries.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. HAR files created 0600, record directory 0700 and exchanges 0600 off Windows (EXT-206).
