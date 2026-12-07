---
id: BL-6526
title: Fix fitness finding EXT-169: the plugin protocol silently ignores `-x`, `ALL_PROXY` and `-u`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitLibrary/SystemHelperProcessStarter.cs, Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt169Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6526 — Fix fitness finding EXT-169: the plugin protocol silently ignores `-x`, `ALL_PROXY` and `-u`

## Goal

EXT-169 from the outside fitness review of 2026-12-07T0124 no longer reproduces: the plugin protocol silently ignores `-x`, `ALL_PROXY` and `-u`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-169`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs) · **Area:** plugin protocol (`curl-proto-<scheme>` helpers) · **Flag:** weakens security (a selected proxy is bypassed silently)
- **Setup:** a helper `curl-proto-demo.cmd` on `PATH` that prints its arguments and environment and exits 0.
- **Repro:**
  - `curl-port -sS -x http://127.0.0.1:28082 demo://host/x -o NUL -w "[%{exitcode}]\n"`
  - `ALL_PROXY=socks5://127.0.0.1:28082 curl-port -sS demo://host/x`
  - `curl-port -sS -u U:PW demo://host/x`
- **Expected:** ADR-1546 says no extended protocol connects directly when a proxy is selected. Either hand the proxy (and `-u`) to the helper (for example in documented environment variables), or refuse with a clear error (exit 4 or 97) when a proxy or credentials are given.
- **Actual:** the helper runs and the command exits 0; neither the proxy nor `-u U:PW` reaches the helper, and nothing is printed about it.
- **Likely location:** `Extended/Protocols/Plugin/…/SystemHelperProcessStarter.cs`.
- **Acceptance check:** each repro either refuses with a message naming the ignored option, or the helper's environment shows the proxy URL and credentials as documented.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] each repro either refuses with a message naming the ignored option, or the helper's environment shows the proxy URL and credentials as documented.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Plugin/Curl.Extended.Protocol.Plugin.UnitTests/FitnessExt169Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 01891624 4aad74e3 06ae493a efc6e1b7.
