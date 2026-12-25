---
id: BL-7046
title: Fix fitness findings STD-559, STD-560: redirect url_effective normalisation and xn-- labels
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7046 — Fix fitness findings STD-559, STD-560: redirect url_effective normalisation and xn-- labels

## Goal

Findings STD-559, STD-560 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-559: `%{url_effective}` after a followed redirect is not normalised

- **Severity:** Low. **Confidence:** Confirmed. **Platform:** both.
- **Set-up:** server answers 302 with the Location below.
- **Repro:** `curl -s -L -o o -w "%{url_effective}" http://127.0.0.1:P/`

| Location | curl | port |
|---|---|---|
| `HTTP://127.0.0.1:1/a/../b?x y` | `http://127.0.0.1:1/b?x+y` | `HTTP://127.0.0.1:1/a/../b?x+y` |
| `http://127.0.0.1:01/x` | `http://127.0.0.1:1/x` | `http://127.0.0.1:01/x` |
| `http://127.0.0.1:1/%7ea/./b` | `http://127.0.0.1:1/%7Ea/b` | `http://127.0.0.1:1/%7ea/b` |

- **Source:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs`.
- **Acceptance:** the three outputs match curl.

### STD-560: A non-ASCII label starting `xn--` is accepted

- **Severity:** Low. **Confidence:** Confirmed. **Platform:** both.
- **Repro:** `curl -sS -x http://127.0.0.1:P http://xn--ü.example/`
- **Expected:** `curl: (3) URL using bad/illegal format or missing URL`, exit 3.
- **Actual:** exit 0, sends `Host: xn--xn---3ra.example`. This also breaks the port's own documented rule against `--` in positions 3 and 4.
- **Source:** not located; IDN host conversion.
- **Acceptance:** exit 3, nothing sent.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-559's acceptance check holds on the platforms it names.
- [x] STD-560's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-23 (session lane 1): fixed. Cause: a followed target's effective URL only had spaces and host escapes rewritten, and a non-ASCII `xn--` label passed the hyphen rule. The rebuilding moved to `Curl.Core`'s `EffectiveUrlText`; escapes in a followed target are upper-cased (so the request carries them too, as curl 8.24.0's does). All re-measured against curl 8.24.0 (Windows) and matched with the built curl.
- Seen, not changed: curl 8.24.0 also upper-cases path escapes of a URL given on the command line (filed as its own task).

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: f4358583 fcbea9f9 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51280774001 passed on Windows, Linux and quality; macOS tests are skipped
