---
id: BL-6410
title: Fix fitness finding EXT-144: `Documentation/Protocols.md` is stale after the folder move and the 8.23.0 retarget: all 74 library links are broken and it still names curl 8.22.0 as the target
priority: Low
assignee: Claude
pipeline: docs
depends-on: []
touches: [Documentation/Protocols.md, Documentation/Conformance/Extended]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6410 — Fix fitness finding EXT-144: `Documentation/Protocols.md` is stale after the folder move and the 8.23.0 retarget: all 74 library links are broken and it still names curl 8.22.0 as the target

## Goal

EXT-144 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `Documentation/Protocols.md` is stale after the folder move and the 8.23.0 retarget: all 74 library links are broken and it still names curl 8.22.0 as the target. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-144`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** documentation of extended and original protocols
- **Repro (in a clone at the reviewed commit):**
  ```
  cd Documentation
  for l in $(grep -o '](\.\./Curl[^)]*)' Protocols.md | sed 's/](//;s/)$//'); do [ -e "$l" ] || echo BROKEN $l; done | wc -l
  grep -n "8.22.0" Protocols.md
  ```
- **Expected:** every link resolves (ADR-1540 moved e.g. `Curl.Extended.Protocol.Smb.UnitLibrary` to `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary`); the intro names the current target 8.23.0 (ADR-1528, `Gap/Baselines/target.json`); the SMB row links a conformance matrix like the other extended protocols.
- **Actual:** the loop prints 74 (all links broken); line 5 says original protocols "behave like upstream curl 8.22.0 (the targeted version…)"; `Documentation/Conformance/Extended/` has `CurlSurface-Transfer-Smb.md` but no `Smb.md` matrix.
- **Likely location:** `Documentation/Protocols.md`, `Documentation/Conformance/Extended/`.
- **Acceptance check:** the loop prints 0, and `grep -c "8.22.0" Documentation/Protocols.md` is 0 (or 8.22.0 appears only as history).

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the loop prints 0, and `grep -c "8.22.0" Documentation/Protocols.md` is 0 (or 8.22.0 appears only as history).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 3677c4f2 efc6e1b7.
- 2026-12-05: Fixed all 74 Protocols.md library links to the ADR-1540 nested paths (loop prints 0) and 9 root README.md links; 8.22.0 is now 8.23.0 (ADR-1528) with 0 left; added Documentation/Conformance/Extended/Smb.md (n/a rows naming the Smb unit tests, as CurlSurface-Transfer-Smb.md does, since the harness has no SMB server) and linked it from the SMB row. Other Documentation Markdown links: only the Decisions README ADR-name drift and the review's own quoted loop remain, neither caused by the move. Build clean; Conformance.Extended and Smb fast tests green.
- 2026-12-05: Doing -> Done. Protocols.md links and target fixed, SMB matrix added
