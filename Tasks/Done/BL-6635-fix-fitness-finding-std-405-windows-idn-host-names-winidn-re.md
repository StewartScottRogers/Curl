---
id: BL-6635
title: Fix fitness finding STD-405: Windows IDN: host names WinIDN refuses are accepted and contacted (exit 0 instead of 3)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd405Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6635 â€” Fix fitness finding STD-405: Windows IDN: host names WinIDN refuses are accepted and contacted (exit 0 instead of 3)

## Goal

STD-405 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows IDN: host names WinIDN refuses are accepted and contacted (exit 0 instead of 3). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-405`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** URL host names · **Platforms:** Windows
- **Repro:** host-echo server on `127.0.0.1:P`; `curl -sS -m 5 --connect-to ::127.0.0.1:P -w "[%{exitcode}]" "http://<host>/p"` for each host below.
- **Expected** (System32 curl 8.23.0): `curl: (3) URL using bad/illegal format or missing URL`, exit 3, no connection, for every host.
- **Actual** (exit 0; `Host:` sent): `⒈.example` (U+2488) → `xn--tsh.example`; `a․b.example` (U+2024) → `xn--ab-l3t.example`; `a᠎b.example` → `ab.example`; `x\U000E0001.example` → `xn--x-u011m.example`; `münchen..example` → `xn--mnchen-3ya..example`; `.münchen.example` → `.xn--mnchen-3ya.example`; `a。.example` → `a..example`. Pure-ASCII `a..example` and `.a.example` are accepted by both, so only labels that went through IDN conversion differ.
- **Likely location:** `CurlUrlHostNameMapping.cs` (its summary says "Disallowed characters stay as they are"): on Windows refuse disallowed code points, empty labels after mapping, and leading empty labels with exit 3, as `IdnToAscii` does.
- **Acceptance check:** each repro exits 3 with that message and the server sees no request.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] each repro exits 3 with that message and the server sees no request.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd405Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: CurlUrlHostNameMapping kept disallowed characters and empty labels; WinIDN refuses them (exit 3). Fix: with the transitional (Windows) flag, refused characters and empty labels but a trailing one become U+FFFD, which CurlUrlHost refuses (ADR-1607). Disallowed set is measured plus a Unicode-category approximation. Test: FitnessStd405Tests (per platform with OSCondition); Linux-answer rows in Cgr059 tests pinned to non-Windows. Linux/macOS unchanged. System32 curl.exe 8.23.0 measured for each listed host.
## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 0a890690 c61431a6 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Windows refuses WinIDN-refused characters and empty labels (ADR-1607); Linux unchanged
