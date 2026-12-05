---
id: BL-6400
title: Fix fitness finding STD-294: `%{url_effective}` after an absolute `Location` containing spaces keeps the raw spaces
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Transfer/Core/Curl.Core.UnitTests/RedirectFollowerEffectiveUrlNormalisationTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6400 — Fix fitness finding STD-294: `%{url_effective}` after an absolute `Location` containing spaces keeps the raw spaces

## Goal

STD-294 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `%{url_effective}` after an absolute `Location` containing spaces keeps the raw spaces. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-294`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** redirects, write-out
- **Repro:** a mock answers `302` with `Location: http://127.0.0.1:P/echo?q=a b`: `curl -sS -L -o NUL -w "[%{url_effective}]" <mock>`; also `Location: http://127.0.0.1:P/echo#frag ment`.
- **Expected (REF1 8.23.0):** `[http://127.0.0.1:P/echo?q=a+b]` and `…/echo#frag%20ment`.
- **Actual (.NET):** `[http://127.0.0.1:P/echo?q=a b]` and `#frag ment`. The request line on the wire is right (`GET /echo?q=a+b`); a relative `Location` matches REF1.
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs`: the effective URL keeps the raw `Location` instead of the normalised URL.
- **Acceptance check:** the repro prints `?q=a+b` and `#frag%20ment`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `?q=a+b` and `#frag%20ment`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/RedirectFollowerEffectiveUrlNormalisationTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-05 with curl 8.23.0 (Schannel) against a PowerShell 302 mock: Location http://127.0.0.1:P/echo?q=a b gives [http://127.0.0.1:P/echo?q=a+b]; .../echo#frag ment gives [.../echo#frag%20ment]. Curl now: same (unit tests pin both and the mixed path/query/fragment case).

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: b35744b4 4ab65f5e 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. url_effective after an absolute Location with spaces shows ?q=a+b and #frag%20ment as curl 8.23.0
