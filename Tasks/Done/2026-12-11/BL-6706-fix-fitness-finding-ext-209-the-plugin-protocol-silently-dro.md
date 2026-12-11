---
id: BL-6706
title: Fix fitness finding EXT-209: the plugin protocol silently drops other credential headers and cookies
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/HelperProtocolHandler.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6706 â€” Fix fitness finding EXT-209: the plugin protocol silently drops other credential headers and cookies

## Goal

EXT-209 from the outside fitness review of 2026-12-10T2143 no longer reproduces: the plugin protocol silently drops other credential headers and cookies. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** plugin protocol
- **Impact:** silent wrong operation — credentials are dropped with exit 0.
- **Setup:** the helper of EXT-208.
- **Repro:** each exits 0 and the helper receives only `get r7ok://host/p`: `curl -sS -H "X-Api-Key: K" r7ok://host/p -w "[%{exitcode}]"`; `curl -sS -H "Proxy-Authorization: Basic X" r7ok://host/p`; `curl -sS -b s=1 r7ok://host/p`.
- **Expected:** ADR-1552 and its EXT-199 addendum refuse what the helper "cannot be handed", so nothing the user asked for is dropped; ADR-1571 treats every request header not on its known-safe list as a possible credential and says a session cookie "authenticates as a key does". Any `-H` header off that list, and `-b`, should exit 4 as `Authorization` does.
- **Actual:** exit 0 with the helper's body; the headers and cookie are dropped.
- **Likely location:** `HelperProtocolHandler.cs` (`BearerRefusal`, `OptionRefusal`).
- **Acceptance check:** each repro exits 4 with a message naming the header or `-b`; `-H "Accept: x"` still runs.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Any -H header off ADR-1571's safe list (and -b strings or files) now fails exit 4 naming it, before the helper starts; Accept etc. still run. HelperProtocolHandler.cs only; tests in FitnessExt199Tests; ADR-1552 Addendum 2. Gates 100/100, CX 10; Plugin tests 93 pass; Conformance.Extended 1739 pass.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-10: Doing -> Done. Plugin helper refuses non-safe-list -H headers and -b with exit 4 (ADR-1552 addendum 2)
