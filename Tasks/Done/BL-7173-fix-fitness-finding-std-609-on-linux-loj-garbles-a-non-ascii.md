---
id: BL-7173
title: Fix fitness finding STD-609: On Linux, `-LOJ` garbles a non-ASCII name taken from `Location`
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/RedirectLocationFileName.cs, Hosts/Curl/Curl.Console/RemoteHeaderNameStream.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7173 — Fix fitness finding STD-609: On Linux, `-LOJ` garbles a non-ASCII name taken from `Location`

## Goal

Finding STD-609 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-609 [Medium] (new): On Linux, `-LOJ` garbles a non-ASCII name taken from `Location`

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Medium. **Confidence:** Confirmed. **Area:** `-J`, `-L`. **Platform:** Linux.
- **Set-up:** `/u` answers `302` with `Location: /été.txt` as raw UTF-8 bytes.
- **Repro:** `curl -sS -LOJ U/u; ls`
- **Expected:** file `été.txt`, the raw header bytes.
- **Actual:** exit 0, file `Ã©tÃ©.txt`. `日本.zip` is garbled the same way.
- **Notes:** percent-encoded names are correct, and so is `Content-Disposition`. Bytes 80 to 9F are dropped from the name on both platforms: on Windows, `Location: /a<80><9F>.txt` saves `a.txt` where curl saves `a€Ÿ.txt`.
- **Likely source:** `RedirectLocationFileName.Find`, called from `RemoteHeaderNameStream.cs`. It appears to read the line as Latin-1.
- **Acceptance:** `ls` shows `été.txt`.

## Acceptance criteria

- [x] STD-609's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `RedirectLocationFileName.Find` read the line as Latin-1. It now reads the name in the encoding the
  `Content-Disposition` name is read in (UTF-8, raw bytes kept), on every platform (ADR-1850). No platform branch is
  needed, so none was added. Committed as `fix(console): BL-7173`.
- Checked on 2026-12-23 with this build and a loopback server: Linux (WSL, `dotnet publish` to a temporary folder)
  `-sS -LOJ` creates `été.txt` and `日本.zip` with the header's UTF-8 bytes; Windows creates `été.txt`, as System32 curl does.
- Not matched: the finding's Windows note (`a€Ÿ.txt` for bytes 80 9F) is the mingw 8.24.0 build's ANSI reading (ADR-1850).
- The last box is the solution-wide run, left for CI. Curl.Console.UnitTests 3964 passed, 43 skipped; gates 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: ffa5ce4c be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
