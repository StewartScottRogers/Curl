---
id: BL-7172
title: Fix fitness finding STD-608: Saving cookies, HSTS or alt-svc removes group and other permissions
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7172 — Fix fitness finding STD-608: Saving cookies, HSTS or alt-svc removes group and other permissions

## Goal

Finding STD-608 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-608 [Medium] (new): Saving cookies, HSTS or alt-svc removes group and other permissions

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Medium (a shared cookie jar silently stops being shared; with a foreign group it can become readable by another group). **Confidence:** Confirmed. **Area:** `-c`, `--hsts`, `--alt-svc`. **Platform:** Linux. This is a gap left by the STD-521 fix.
- **Repro 1:** `umask 022; : > j; chmod 660 j; curl -sS -c j U/ -o /dev/null; stat -c %a j`
- **Expected 1:** `660`. 666 and 2660 are also kept.
- **Actual 1:** `640`. 666 becomes 644, and 2660 becomes 2640. With umask 077 the result is 600.
- **Repro 2:** as repro 1, but first give the file to another group the user belongs to (`chgrp docker j`).
- **Expected 2:** `600`, group = the user's primary group.
- **Actual 2:** `640`, so the primary group can now read the cookies.
- **Likely source:** `Transfer/Core/Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs`, `OpenForReplace`. The temporary file is created with the old mode "narrowed by the umask" (ADR-1368). curl 8.24.0 does not narrow it.
- **Acceptance:** repro 1 gives 660 for all three options. Repro 2 gives 600.

## Acceptance criteria

- [x] STD-608's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in the commit "fix(core): BL-7172" (ADR-1880). Cause: the replacement file was created with the old mode narrowed by the umask; curl 8.24.0 creates it 0600 and, when owner and group match, gives it the exact old mode with fchmod.

Checked on 2026-12-23: curl built from this change (self-contained linux-x64, not Native AOT) in WSL Ubuntu, -c, --hsts and --alt-svc: 660, 666 and 2660 kept under umask 022 and 077; a file of another group became 600 in the primary group. curlimages/curl:8.24.0 gave the same. Curl.Core Replace and OwnerOnly tests also passed on Linux in the dotnet/sdk:10.0 container, with a throwaway chgrp test.

Gates: measured from Curl.Core.UnitTests alone; no changed member is outside a gate (PhysicalFileSystem.OpenForAppend, unchanged, shows 50% branch from that project alone).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 537c4951 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
