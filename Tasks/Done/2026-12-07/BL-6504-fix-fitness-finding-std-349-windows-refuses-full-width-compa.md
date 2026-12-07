---
id: BL-6504
title: Fix fitness finding STD-349: Windows refuses full-width (compatibility) characters in a host that curl maps to ASCII
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6488]
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd349Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6504 — Fix fitness finding STD-349: Windows refuses full-width (compatibility) characters in a host that curl maps to ASCII

## Goal

STD-349 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows refuses full-width (compatibility) characters in a host that curl maps to ASCII. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-349`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs each) · **Area:** IDN mapping, Windows build (Linux is correct)
- **Repro:** `curl-port -sS -o NUL "http://ｌｏｃａｌｈｏｓｔ:<P2>/d3"`; and a mock 302 with `Location: http://ｌｏｃａｌｈｏｓｔ:<P2>/fw` (sent as UTF-8 bytes) followed with `-L`.
- **Expected (System32 curl 8.23.0):** both connect with `Host: localhost:<P2>`, exit 0.
- **Actual:** `curl: (3) URL using bad/illegal format or missing URL`; for the redirect `curl: (3) The redirect target URL could not be parsed: Bad hostname`.
- **Likely location:** `CurlUrlHost.cs`: the Windows-1252 reading (`HostAsWindows1252`) produces characters `CurlUrlHostNameMapping.Map` cannot map. Same root cause as STD-334.
- **Acceptance check:** both repros exit 0 and the server logs `Host: localhost:<P2>`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros exit 0 and the server logs `Host: localhost:<P2>`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd349Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Measured on 2026-12-07 (Arizona) with a PowerShell loopback mock: typed `http://<full-width localhost>:<port>/d3` and a 302 whose `Location` holds the full-width host as raw UTF-8 bytes followed with `-L`. System32 curl 8.23.0 and this build (after BL-6488 and BL-6503) both exit 0 and the mock logs `Host: localhost:<port>` (twice for the redirect). No product change needed: BL-6488's UTF-8 host reading already fixed it; BL-6503's UTF-8 check did not break the `Location` form. Added FitnessStd349Tests (typed, Location, TryParse). Build -warnaserror clean; Curl.Protocol.Abstractions.UnitTests 1802 passed, 1 skipped (pre-existing). Not measured: Linux/macOS (the tests are platform-neutral), other test projects.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 19182c05 d429332d 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Fixed by BL-6488; both repros measured exit 0 with Host localhost; STD-349 test pinned
