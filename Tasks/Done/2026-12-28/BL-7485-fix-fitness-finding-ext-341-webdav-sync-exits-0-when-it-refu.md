---
id: BL-7485
title: Fix fitness finding EXT-341: --webdav-sync exits 0 when it refused members
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/CLAUDE.md, Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Transfer/WebDavSyncTransferHook.cs, Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/WebDavToolsExtension.cs, Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitTests/Transfer/WebDavSyncTransferHookTests.cs, Documentation/Planning/Decisions/ADR-2004-a-download-verifier-judges-the-whole-file-and-dane-asks-its-resolver-through-the-proxy.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7485 — Fix fitness finding EXT-341: --webdav-sync exits 0 when it refused members

## Goal

EXT-341 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-341 [Low] (new): `--webdav-sync` exits 0 when it refused members, so an incomplete copy looks like success

- Confidence: Confirmed
- Protocol/area: --webdav-sync
- Repro: PROPFIND lists members `con.txt`, `aux.`, `x%3Ay`, `trail%20`, `dot`. `curl -sS --webdav-sync sy http://127.0.0.1:P/dav/names/`
- Expected: a non-zero exit (as the case-collision refusal gives, exit 23) since not every member was copied.
- Actual: `refused <href>` lines on stdout, only `dot` downloaded, exit 0, empty stderr. (ADR-1164 decides to refuse the names; it does not decide the exit status.)
- Likely location: WebDavSync transfer flow / WebDavSyncPlanner.
- Acceptance check: the command exits 23 and names the refused members.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-341's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in 6b4028a219, session lane 6, 2026-12-27; ADR-2004, which amends ADR-1164. A unit test pinned the old success; it now expects exit 23.
- Cause: a refused member was written to the output and then forgotten. The sync now remembers every refusal in the tree, copies the rest, and ends with
  exit 23 and a message naming the first ten; standard output names them all. A download that fails, or a case collision, still ends the sync with its own message.
- Run end to end on Windows with the finding's five names: `dot` copied, the other four named, exit 23.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52212735766; its Windows job on a second try, after ws case 2708 timed out on a stalled machine).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 20da4768 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52225098129 passed
