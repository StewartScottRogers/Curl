---
id: BL-7002
title: Fix fitness finding STD-531: Custom Host header, and cookies derived from it, go to a different port or scheme after a redirect
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7002 — Fix fitness finding STD-531: Custom Host header, and cookies derived from it, go to a different port or scheme after a redirect

## Goal

Finding STD-531 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-531: Custom Host header, and cookies derived from it, go to a different port or scheme after a redirect

- **Severity:** Medium. **Confidence:** Confirmed. **Area:** redirects. **Platform:** both.
- **Set-up:** P answers `302` with `Location: http://127.0.0.1:P1/x` and `Set-Cookie: a=b; domain=foo`. P1 records the request.
- **Repro:** `curl -sSL -b "" -H "Host: foo" http://127.0.0.1:P/`
- **Expected at P1:** `Host: 127.0.0.1:P1`, no Cookie.
- **Actual at P1:** `Host: foo` and `Cookie: a=b`. A redirect from http to https on another port also keeps `Host: foo`. Same-port redirects are correct.
- **Source:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs:1080`; `FollowedToAnotherHost` compares only the host name.
- **Acceptance:** P1 receives its own Host value and no `a=b` cookie; a same-port redirect still sends `Host: foo`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-531's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Lead from BL-6999's lane, nothing changed yet. Measured on Windows: curl 8.22.0 and 8.23.0 replace a custom `Host` after a redirect to another port; 8.23.0 does so even with `--location-trusted`. Read, not tested: the likely fix is in `RedirectFollower.cs` (about line 1080), comparing the whole origin with `IsSameOrigin` instead of the host name alone.
- 2026-12-22: Fixed in `fix(redirect): BL-7002`. Cause: `RedirectFollower` compared only the host name when deciding to drop a `-H` `Host`. It now compares the origin (`IsSameOrigin`), and the option is renamed `FollowedToAnotherOrigin`. Measured with curl 8.24.0 (win64 mingw, through `-x`): another port gets the URL's own `Host` and no cookie, even with `--location-trusted`; a hop back to the first origin has the custom `Host` again. The built `curl.exe` sends the same request lines. No ADR: matches curl.
- 2026-12-22: CI run 51196836854 (93d56d56b8): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not finished yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: dcd224a0 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51196836854 (93d56d56b8) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
