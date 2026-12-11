---
id: BL-6690
title: Fix fitness finding STD-433: Windows IDN: a Unicode host with a misplaced hyphen is refused with exit 3; curl (WinIDN) accepts and contacts it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6690 â€” Fix fitness finding STD-433: Windows IDN: a Unicode host with a misplaced hyphen is refused with exit 3; curl (WinIDN) accepts and contacts it

## Goal

STD-433 from the outside fitness review of 2026-12-10T2143 no longer reproduces: Windows IDN: a Unicode host with a misplaced hyphen is refused with exit 3; curl (WinIDN) accepts and contacts it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** URL host names, IDN · **Platform:** Windows
- **Server:** any HTTP server on `127.0.0.1:P` that echoes the `Host` header.
- **Repro:** `curl -sS -m 5 --connect-to ::127.0.0.1:P -w "[%{exitcode}]" "http://-ü.example/p"`. Also the hosts `ü-.example`, `-ü-.example`, `ab--ü.example`, `üb--c.example`, `x.-ü.example`, `ü.-a.example`; also `--connect-to "-ü.example::127.0.0.1:P"` and `-x http://127.0.0.1:P`.
- **Expected (System32 curl 8.23.0):** exit 0; the server sees `Host:` `xn----eha.example` (for `-ü.example`), `xn----dha.example` (`ü-.example`), `xn-----xka.example` (`-ü-.example`), `xn--ab---3ra.example` (`ab--ü.example`), `xn--b--c-zra.example` (`üb--c.example`), `x.xn----eha.example` (`x.-ü.example`), `xn--tda.-a.example` (`ü.-a.example`). WinIDN does no hyphen check. `--resolve "-ü.example:80:127.0.0.1"` gives `curl: (6) Could not resolve host: xn----eha.example`.
- **Actual:** `curl: (3) URL using bad/illegal format or missing URL`, exit 3, no connection; the `--resolve` form exits 3 instead of 6. Pure-ASCII `-a.example` and `a-.example` are accepted, as by curl.
- **Likely location:** `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs`, `ToAsciiLabel` → `HasMisplacedHyphen`. This is libidn2's rule (CGR-059), applied on Windows too and to every label once any label is non-ASCII. On Windows skip it, as `IdnToAscii` does. Regression from the STD-405 fix.
- **Acceptance check:** on Windows the repro prints `Host: xn----eha.example[0]`; `ab--ü.example` sends `xn--ab---3ra.example`; `ü.-a.example` sends `xn--tda.-a.example`. Linux behaviour is unchanged.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] The finding's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Deferred. Upstream curl defect under ADR-1611: WinIDN accepts labels IDNA2008/UTS46 forbid; Curl's refusal is correct. Recorded in Documentation/Known-Upstream-Curl-Defects.md.
