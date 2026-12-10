---
id: BL-6615
title: Fix fitness finding STD-404: Windows IDN: capital sharp s ẞ (U+1E9E) is mapped to ß and punycoded; curl 8.23.0 (WinIDN) maps it to ss (gap in the STD-367 fix)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd404Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6615 â€” Fix fitness finding STD-404: Windows IDN: capital sharp s ẞ (U+1E9E) is mapped to ß and punycoded; curl 8.23.0 (WinIDN) maps it to ss (gap in the STD-367 fix)

## Goal

STD-404 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows IDN: capital sharp s ẞ (U+1E9E) is mapped to ß and punycoded; curl 8.23.0 (WinIDN) maps it to ss (gap in the STD-367 fix). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-404`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (a different registrable host is contacted, exit 0) · **Confidence:** Confirmed · **Area:** URL host names · **Platforms:** Windows
- **Repro:** a server on `127.0.0.1:P` that echoes the `Host` header; `curl -sS --connect-to ::127.0.0.1:P http://ẞ.example/p`; also `ẞẞ.example`, `xẞy.example`, and `-x http://127.0.0.1:P` instead of `--connect-to`.
- **Expected** (System32 curl 8.23.0): `Host: ss.example`, `ssss.example`, `xssy.example`.
- **Actual:** `Host: xn--zca.example`, `xn--zcaa.example`, `xn--xy-gia.example`, exit 0.
- **Likely location:** `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs`, `AppendMapped`: the transitional deviation map (`ß`→`ss`, `ς`→`σ`) is checked only against the input character; U+1E9E is table-mapped to `ß` and the deviation is never applied to the result. Apply the deviations after table mapping (ADR-1570).
- **Acceptance check:** the three repros log `ss.example`, `ssss.example`, `xssy.example` on Windows; Linux unchanged.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the three repros log `ss.example`, `ssss.example`, `xssy.example` on Windows; Linux unchanged.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd404Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: AppendMapped checked the transitional deviation only against the input character; U+1E9E is table-mapped to ß and the result was never mapped. Fix: the deviations (ß to ss, final sigma to σ) are applied to the mapped text as well (CurlUrlHostNameMapping.MapTransitionalDeviations). Test: FitnessStd404Tests (Windows and non-Windows pinned with OSCondition); two Linux-answer rows for U+1E9E in CurlUrlHostNameMappingTests moved there. Linux/macOS unchanged.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 5d904d7a fef81192 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Deviations now apply to table-mapped text; U+1E9E maps to ss on Windows
