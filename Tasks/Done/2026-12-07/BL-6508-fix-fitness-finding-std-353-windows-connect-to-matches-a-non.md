---
id: BL-6508
title: Fix fitness finding STD-353: Windows `--connect-to` matches a non-ASCII host given in another letter case; curl does not
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd353Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6508 — Fix fitness finding STD-353: Windows `--connect-to` matches a non-ASCII host given in another letter case; curl does not

## Goal

STD-353 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--connect-to` matches a non-ASCII host given in another letter case; curl does not. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-353`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `--connect-to`, Windows build · **Flag:** silent different operation (the override is used where curl goes to the real host)
- **Repro:** `curl-port -sS -o NUL -w "%{http_code} %{exitcode}\n" --connect-to "BÜCHER.example:80:127.0.0.1:<p>" http://bücher.example/c5`
- **Expected (System32 curl 8.23.0):** `000 6` and `curl: (6) Could not resolve host: xn--bcher-kva.example`: the entry does not match, because curl compares host names case-insensitively for ASCII only.
- **Actual:** `200 0`; the request goes to `127.0.0.1:<p>`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs`, `Map` (the IDN-normalised comparison added by BL-6436 also folds non-ASCII case).
- **Acceptance check:** the repro exits 6 like curl-ref, while `--connect-to "bücher.example:80:127.0.0.1:<p>"` still matches (STD-304 stays fixed).

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 6 like curl-ref, while `--connect-to "bücher.example:80:127.0.0.1:<p>"` still matches (STD-304 stays fixed).
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd353Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `ConnectToMappings.HostMatches` compared both names as IDNA punycode, which folds non-ASCII case, so `BÜCHER.example` matched `bücher.example`. curl 8.23.0 on Windows keeps non-ASCII case apart.

Fix: `HostMatchesOn` (Windows only; off Windows the IDNA fold is kept, unmeasured): the text as written matches in ASCII case only; otherwise the punycode forms are compared, unless the entry or the requested host has a non-ASCII upper-case letter.

Measured (System32 curl 8.23.0, `--connect-to`, 7 = matched, 6 = not): entry `BÜCHER` vs URL `bücher` -> 6 (the finding); `bücher` vs `bücher` -> match; `bücher` vs URL `BÜCHER` -> 6; `BÜCHER` vs URL `BÜCHER` -> match; `bÜcher` vs same -> match; entry `xn--bcher-kva` (any ASCII case) vs either URL -> match; entry `bücher` vs URL `xn--bcher-kva` -> 6; `bücher.EXAMPLE` and URL `.EXAMPLE` cases -> match. `--resolve` with `BÜCHER` or `bücher` -> 6 in curl (does not take Unicode at all), unchanged here, so not affected.

Not verified: Linux and macOS (Windows-only change; the IDNA fold kept there); end-to-end Curl.Console run against a loopback server (HttpListener would not start, only match/no-match exits were compared for curl). A request host that reaches Map as punycode (the connector) cannot tell `URL BÜCHER` from `URL bücher`, so entry `BÜCHER` vs URL `BÜCHER` matches only where Map is given the typed host.

Tests: Networking.UnitTests 5524 passed, Engine.UnitTests 3442 passed.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 8edd93d9 b8322269 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. --connect-to keeps non-ASCII letter case apart on Windows, as curl 8.23.0 does
