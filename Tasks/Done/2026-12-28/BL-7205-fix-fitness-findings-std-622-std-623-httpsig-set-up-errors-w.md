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
completed: 2026-12-28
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

The review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against `0de3079344`, found it again. Its newer wording, verbatim, wins where the two differ:

### STD-622 [Low] (NOT FIXED): HTTPSIG set-up errors lack curl's final error line

- Confidence: Confirmed (Windows)
- Protocol/area: HTTP, --httpsig-*
- Repro: `curl -sS --httpsig-algo ed25519 --httpsig-keyid k --httpsig-key @nofile http://127.0.0.1:P/` ; also `--httpsig-algo bogus --httpsig-keyid k --httpsig-key abcd`, and leaving out --httpsig-key or --httpsig-keyid.
- Expected: after the specific message, a last line `curl: (26) Failed to open/read local data from file/application` (unreadable key, exit 26) or `curl: (2) Failed initialization` (others, exit 2).
- Actual: the specific message and exit code only; the last line is missing.
- Likely location: HTTPSIG set-up error reporting in the console host (not located).
- Acceptance check: stderr equals curl's in all four cases.

### STD-623 [Low] (NOT FIXED): `%{method}` is wrong after `-C 5 -d x`

- Confidence: Confirmed
- Protocol/area: HTTP, -w
- Repro: any HTTP server on port P; `curl -sS -C 5 -d x -w "%{method} %{exitcode}" http://127.0.0.1:P/a`
- Expected: `curl: (43) HTTP upload cannot be resumed`, stdout `GET 43`, exit 43.
- Actual: same stderr and exit, stdout `POST 43`.
- Likely location: the write-out method value for a transfer refused before the request is built (not located).
- Acceptance check: the repro prints `GET 43`.

## Acceptance criteria

- [x] STD-622's acceptance check holds on the platforms it names.
- [x] STD-623's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit 421d32725a.
- STD-622: no curl 8.24.0 on this computer has `--httpsig` (Windows official, curlimages, byo-curl), so the last line is the finding's own text. The exit 43 cases keep one line, unmeasured.
- STD-623: `GET 43` measured on Windows and Linux (also with `-X PUT` and `-F`).

## Log

- 2026-12-23: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 2d80b23d 98c9fed1 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52260939179 passed
