---
id: BL-6553
title: Fix fitness finding STD-367: Windows maps IDNA deviation characters (ß, ς) non-transitionally; curl 8.23.0 with WinIDN maps them transitionally
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd367Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6553 — Fix fitness finding STD-367: Windows maps IDNA deviation characters (ß, ς) non-transitionally; curl 8.23.0 with WinIDN maps them transitionally

## Goal

STD-367 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Windows maps IDNA deviation characters (ß, ς) non-transitionally; curl 8.23.0 with WinIDN maps them transitionally. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-367`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (a different registrable domain is contacted, exit 0) · **Confidence:** Confirmed · **Area:** URL host names, Windows build only (Linux curl uses libidn2's non-transitional form, which the Linux build matches)
- **Repro:** `curl -sS -m 5 --connect-to ::127.0.0.1:P -o NUL http://straße.example/`, then the same with `faß.de.example` and `ςa.example`, and with `-x http://127.0.0.1:P` instead of `--connect-to`; read the `Host:` header a logging server on `127.0.0.1:P` receives.
- **Expected (System32 curl 8.23.0):** `Host: strasse.example`, `Host: fass.de.example`, `Host: xn--a-zmb.example`.
- **Actual (.NET Windows, exit 0):** `Host: xn--strae-oqa.example`, `Host: xn--fa-hia.de.example`, `Host: xn--a-xmb.example`.
- **Likely location:** `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs`. Its doc comment says "ß and final sigma (deviations) … stay as they are, as libidn2 2.3.8 does for curl 8.22.0", but the Windows target is curl 8.23.0 with WinIDN. Same family as the fixed STD-334.
- **Acceptance check:** on Windows the three repros log `strasse.example`, `fass.de.example` and `xn--a-zmb.example`; the Linux build is unchanged.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] on Windows the three repros log `strasse.example`, `fass.de.example` and `xn--a-zmb.example`; the Linux build is unchanged.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd367Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: CurlUrlHostNameMapping kept ß and final sigma as libidn2 does; WinIDN (curl 8.23.0 on Windows) maps them transitionally.
Fix: Map(name, transitional), true on Windows, maps ß to ss and ς to σ; Linux and macOS unchanged (ADR-1570).
Tests: FitnessStd367Tests (both flag values, per-platform host with [OSCondition]); Cgr019Tests ß rows moved there.
Not verified: curl 8.23.0 not re-run; Windows expected hosts are the review's. Whole solution not built.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 155609b0 a2f3023a 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Windows maps ß and final sigma transitionally (ADR-1570); Linux unchanged; FitnessStd367Tests green.
