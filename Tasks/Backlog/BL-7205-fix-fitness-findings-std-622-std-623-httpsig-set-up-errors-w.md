---
id: BL-7205
title: Fix fitness findings STD-622, STD-623: HTTPSIG set-up errors without curl's last line, and %{method} after -C with -d
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/HttpMessageSignatures/Curl.HttpMessageSignatures.UnitLibrary, CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7205 — Fix fitness findings STD-622, STD-623: HTTPSIG set-up errors without curl's last line, and %{method} after -C with -d

## Goal

Findings STD-622, STD-623 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-622 [Low] (new): HTTPSIG set-up errors lack curl's final error line

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** Low / Confirmed on Windows. The Linux references have no HTTPSIG. **Area:** HTTPSIG.
- **Repro:** run an HTTPSIG request with an unreadable key file, then with an unknown algorithm, no key, or no key ID.
- **Expected:** a last line of `curl: (26) Failed to open/read local data from file/application` for the unreadable key, or `curl: (2) Failed initialization` for the others.
- **Actual:** same exit codes, but that line is missing.
- **Likely source:** not located.
- **Acceptance check:** stderr matches curl in all four cases.

### STD-623 [Low] (new): `%{method}` is wrong after `-C 5 -d x`

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** Low / Confirmed. **Area:** `-w`. **Platforms:** Windows, Linux.
- **Repro:** `curl -sS -C 5 -d x -w "%{method} %{exitcode}" http://127.0.0.1:P/`
- **Expected:** `GET 43`. **Actual:** `POST 43`.
- **Likely source:** not located.
- **Acceptance check:** the repro prints `GET 43`.

## Acceptance criteria

- [ ] STD-622's acceptance check holds on the platforms it names.
- [ ] STD-623's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
