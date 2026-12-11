---
id: BL-6567
title: Fix fitness finding STD-380: a refused non-UTF-8 Location: %{url_effective} keeps the original URL and -v lacks the Issue another request line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs, Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd380Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6567 — Fix fitness finding STD-380: a refused non-UTF-8 Location: %{url_effective} keeps the original URL and -v lacks the Issue another request line

## Goal

STD-380 from the outside fitness review of 2026-12-08T2149 no longer reproduces: a refused non-UTF-8 Location: %{url_effective} keeps the original URL and -v lacks the Issue another request line. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-380`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** redirects (what is left of the fixed STD-348)
- **Mock:** answers `HTTP/1.1 302 F\r\nLocation: http://caf\xe9.localhost:P2/\r\nContent-Length: 0\r\n\r\n` (raw byte E9).
- **Repro:** `curl -sS -m 5 -L -o NUL -w "%{url_effective} %{exitcode}\n" http://127.0.0.1:P1/`, and the same with `-v`.
- **Expected (System32 and byo-curl 8.23.0, WSL 8.18):** exit 3, `%{url_effective}` is `http://caf\xe9.localhost:P2/` (raw E9), and `-v` ends with `* Issue another request to this URL: 'http://caf\xe9.localhost:P2/'`.
- **Actual (.NET):** exit 3 (correct), but `%{url_effective}` is `http://127.0.0.1:P1/` and the Issue line is missing.
- **Likely location:** `HttpRedirectLocation.Resolve` / `RedirectFollower`: the refusal happens before the effective URL and the info line are set.
- **Acceptance check:** the repro prints `http://caf\xe9.localhost:P2/ 3`, and `-v` has the Issue line.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `http://caf\xe9.localhost:P2/ 3`, and `-v` has the Issue line.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd380Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the non-UTF-8 host refusal (and an IDN conversion failure) in `RedirectFollower.ParseRefusal` returned before the Issue line was reported and with ReachesTarget false, so `%{url_effective}` kept the original URL. Fix: both IDN-failure refusals now set ReachesTarget, and `Refusal` reports the Issue line for a ParseRefusal that reaches the target. Tests: `FitnessStd380Tests` (Core.UnitTests, 2131 pass). Not verified against a live real curl; the finding states the expected output and no existing test pinned the old behaviour. `HttpRedirectLocation.Resolve` needed no change.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 3d26bb26 8356cbfa 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. refused non-UTF-8 Location now moves url_effective and logs the Issue line
