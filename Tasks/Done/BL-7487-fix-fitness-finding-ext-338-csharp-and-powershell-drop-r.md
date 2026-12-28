---
id: BL-7487
title: Fix fitness finding EXT-338: --csharp and --powershell drop -r
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/GeneratedRequest.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7487 — Fix fitness finding EXT-338: --csharp and --powershell drop -r

## Goal

EXT-338 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-338 [Low] (new): `--csharp` and `--powershell` silently drop `-r`, so the generated program downloads the whole resource

- Confidence: Confirmed
- Protocol/area: code generation
- Repro: `curl -sS -r 5-9 http://127.0.0.1:P/x --csharp r.cs --powershell r.ps1 -o out`
- Expected: a `Range: bytes=5-9` header in the generated code (curl sends one), or a comment/failure saying it is left out (ADR-1138 lists TLS, proxy, cookie-jar, timeout and auth negotiation as left out, not ranges).
- Actual: neither file contains a Range field or a comment; the program sends a plain GET.
- Likely location: GeneratedRequest.cs.
- Acceptance check: r.cs adds `Range: bytes=5-9`.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-338's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

`-r` and a download's `-C` are now written as `Range` (`Content-Range` with a `-d` body, nothing for `-F`), as curl 8.24.0 sent them in 12 recorded cases; `-C` with a body writes code that sends nothing, as curl refuses it (43). Every other request setting is written or named as left out (ADR-2008); `EveryRequestSettingTests` fails on a new property that is neither. Published build: `-r 5-9` gives `Range: bytes=5-9` in both files.

Full gates: GitHub run 52217934477 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 332f54de 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52222367028 passed
