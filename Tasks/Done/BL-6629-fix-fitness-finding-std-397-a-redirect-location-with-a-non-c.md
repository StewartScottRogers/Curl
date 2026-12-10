---
id: BL-6629
title: Fix fitness finding STD-397: a redirect Location with a non-canonical IPv4 host (decimal, hex, %-encoded) is not normalised in %{redirect_url} / %{url_effective}
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd397Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6629 â€” Fix fitness finding STD-397: a redirect Location with a non-canonical IPv4 host (decimal, hex, %-encoded) is not normalised in %{redirect_url} / %{url_effective}

## Goal

STD-397 from the outside fitness review of 2026-12-10T1200 no longer reproduces: a redirect Location with a non-canonical IPv4 host (decimal, hex, %-encoded) is not normalised in %{redirect_url} / %{url_effective}. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-397`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** redirects, write-out · **Platforms:** Windows, Linux
- **Mock:** answers `302` with `Location: http://2130706433:P2/echo`; variants `http://0x7f.1:P2/x` and `http://127.0.0.%31:P2/echo`.
- **Repro:** `curl -sS -o out -w "%{redirect_url}\n" http://127.0.0.1:P/r1` and `curl -sS -L -o out -w "%{url_effective}\n" http://127.0.0.1:P/r1`
- **Expected** (System32, byo-curl 8.23.0): `http://127.0.0.1:P2/echo` (and `http://127.0.0.1:P2/x`).
- **Actual:** `http://2130706433:P2/echo`, `http://0x7f.1:P2/x`, `http://127.0.0.%31:P2/echo`. The request itself is right (`Host: 127.0.0.1:P2`), and a URL typed on the command line is normalised.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs`: build the reported URL from the parsed, normalised host.
- **Acceptance check:** both repros print `http://127.0.0.1:P2/…` for all three forms.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both repros print `http://127.0.0.1:P2/…` for all three forms.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd397Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: NormalizeAbsolute kept an absolute Location authority as sent. Fix: HttpRedirectLocation.WithCanonicalIPv4Host swaps an IPv4 host for the parsed CurlUrl.Host dotted quad (userinfo and port kept). Test: FitnessStd397Tests (decimal, hex, %-encoded, userinfo, name and IPv6 kept).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: bb993e6a 67d13599 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Redirect Location IPv4 host normalised to dotted quad
