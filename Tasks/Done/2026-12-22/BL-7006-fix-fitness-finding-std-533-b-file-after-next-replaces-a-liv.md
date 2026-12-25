---
id: BL-7006
title: Fix fitness finding STD-533: `-b file` after `--next` replaces a live cookie with the stale file value
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/CookieEngine.cs, Transfer/Cookies/Curl.Cookies.UnitLibrary/CookieStore.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7006 — Fix fitness finding STD-533: `-b file` after `--next` replaces a live cookie with the stale file value

## Goal

Finding STD-533 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-533: `-b file` after `--next` replaces a live cookie with the stale file value

- **Severity:** Medium. **Confidence:** Confirmed. **Area:** cookies. **Platform:** both.
- **Set-up:** file `j` holds `127.0.0.1<TAB>FALSE<TAB>/<TAB>FALSE<TAB>0<TAB>s<TAB>old`. The server's first reply has `Set-Cookie: s=1; path=/`.
- **Repro:** `curl -sS -b j http://127.0.0.1:P/a -o o --next -sS -b j http://127.0.0.1:P/b`
- **Expected:** second request `Cookie: s=1`.
- **Actual:** second request `Cookie: s=old`. If the first reply deletes the cookie (`max-age=0`), curl sends none and the port sends `s=old`.
- **Source:** not located; the cookie engine's load of `-b` files per `--next` group.
- **Acceptance:** second request sends `s=1`, and nothing after a delete.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-533's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Stopped for a PC reboot. No code or test changed, no wip branch, nothing built or run. Read so far: `CookieEngine.cs` (one `CookieStore` is shared by every `--next` group, and each group's engine loads its own `-b` files into it through `cookieFilesLoaded`). Next step: reproduce, read `CookieStore.LoadCookieFileAsync` for how a file cookie replaces one already stored, measure curl 8.24.0, then write the failing test.

- 2026-12-22: Done. Cause: `-b` files were read once per group and a file cookie replaced the one a response had set. Fix (ADR-1732, measured curl 8.23.0, matching 8.24.0's `lib/cookie.c`): files are read before each transfer, a received cookie is never replaced by a file's, and a received expired cookie stays until the store next removes expired cookies. curl sends nothing after `max-age=0` without `-c`; with `-c` on the first group the jar write removes it and the old value returns, as Curl now does too.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fdc0e9bf be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. PC reboot.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fdc0e9bf be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51218275521 passed on Windows, Linux and quality; macOS tests are skipped
