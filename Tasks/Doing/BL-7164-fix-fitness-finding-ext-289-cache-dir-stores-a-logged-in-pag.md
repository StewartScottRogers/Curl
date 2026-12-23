---
id: BL-7164
title: Fix fitness finding EXT-289: `--cache-dir` stores a logged-in page under the anonymous key when the cookie came from the same run, and serves it to other sessions
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheableRequest.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7164 — Fix fitness finding EXT-289: `--cache-dir` stores a logged-in page under the anonymous key when the cookie came from the same run, and serves it to other sessions

## Goal

Finding EXT-289 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-289 [High] (new): `--cache-dir` stores a logged-in page under the anonymous key when the cookie came from the same run, and serves it to other sessions

- **Severity / confidence:** High, Confirmed. **Area:** `--cache-dir` with the cookie engine. **Platforms:** Windows, Linux.
- **Set-up:** `/login` answers `Set-Cookie: sid=<user>; path=/`. `/me` answers `Cache-Control: private,max-age=600`, no `Vary`, and echoes the `Cookie` header it got.
- **Repro:**
  1. `curl -s --cache-dir cc -c jar1 http://127.0.0.1:P/login http://127.0.0.1:P/me` (Alice)
  2. `curl -s --cache-dir cc http://127.0.0.1:P/me` (no cookie)
  3. As step 1 with `-c jar2`, where login sets `sid=BOB`
- **Expected:** steps 2 and 3 reach the server. ADR-1614: "serving another session's response is silent wrong operation". It keys `-b name=value` and leaves `-b file` transfers uncached.
- **Actual:** steps 2 and 3 print Alice's page (`ck=sid=ALICE`), exit 0. Step 3 is worst: Bob has just logged in and gets Alice's page.
- **Variants (Windows):**
  - A login by redirect (`-L -c jar`) leaks the same way.
  - `-b s=1 -c jar -L` stores the page under the `s=1` key only.
  - `-b ""` is safe.
- **Likely source:** `CacheableRequest.cs`. `TargetUriOf` checks only `HasCookieFiles`, and `CredentialMaterialOf` sees only `-b` strings. A cookie engine turned on by `-c` alone is missed.
- **Acceptance:** after step 1, step 2 makes a new request without a cookie, and step 3 prints `sid=BOB`.
- **Second check by the orchestrator:** reproduced twice on Windows and twice on Linux with a separate mock; without `--cache-dir` Bob gets his own page.

## Acceptance criteria

- [ ] EXT-289's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c6aab178 be179a8f 06ae493a c271975f efc6e1b7.
