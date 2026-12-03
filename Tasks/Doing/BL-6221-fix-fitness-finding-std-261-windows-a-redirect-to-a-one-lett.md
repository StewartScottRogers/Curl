---
id: BL-6221
title: Fix fitness finding STD-261: Windows: a redirect to a one-letter scheme (X:/y) exits 3 instead of 1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Core.UnitLibrary/RedirectFollower.cs, Curl.Core.UnitTests/RedirectFollowerOneLetterSchemeTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6221 — Fix fitness finding STD-261: Windows: a redirect to a one-letter scheme (X:/y) exits 3 instead of 1

## Goal

STD-261 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows: a redirect to a one-letter scheme (X:/y) exits 3 instead of 1. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP redirects, Windows build (Linux matches).
- **Mock origin:** `127.0.0.1:43080`, `/r?to=<url>` answers 302 with `Location: <url>`.
- **Repro:** `curl -sS -L -o /dev/null "http://127.0.0.1:43080/r?to=X%3A%2Fy"` (also `c:/win/x`, `X:y`).
- **Expected (REF1 8.22):** `curl: (1) The redirect target URL could not be parsed: Unsupported URL scheme`, exit 1.
- **Actual (.NET Windows):** `curl: (3) … No host present`, exit 3; `X:y` gives `Unsupported number of slashes following scheme`, exit 3.
- **Likely location:** `Curl.Core.UnitLibrary/RedirectFollower.cs`, `NamesSchemeCurlCannotParse` (the `driveLetterIsNotScheme` rule).
- **Acceptance check:** the repro prints the REF1 line and exits 1.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the repro prints the REF1 line and exits 1.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Core.UnitTests/RedirectFollowerOneLetterSchemeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 9aeadc25 ffd968a1 06ae493a efc6e1b7.
