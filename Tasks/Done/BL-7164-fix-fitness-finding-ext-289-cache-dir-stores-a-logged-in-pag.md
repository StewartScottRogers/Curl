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
completed: 2026-12-23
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

- [x] EXT-289's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the cache looked only at `HasCookieFiles`, but `-c` alone also turns the cookie engine on. `HttpRequestOptions.MaySendStoredCookies`, set by the engine's own test for turning itself on, now keeps every such transfer out of the cache (ADR-1811).
- Measured end to end on Linux (the published `linux-x64` curl in WSL, a loopback Kestrel server, stopped afterwards): after Alice's step 1, step 2 made a new request without a cookie and step 3 printed `sid=BOB`; the `-L -c jar` and `-b s=1 -c jar -L` variants leaked nothing to the runs after them; `/me` without a cookie engine was still answered from the cache the second time.
- Not measured: Windows end to end (this session was not permitted to run the built Windows binary; the unit tests ran there), so the first criterion stays unticked.
- Tests: HttpCache 247, Engine 3639, Extended conformance 1751, Composition 90, Console 3927, Networking 6597, all passed. Gates: 0 failing members in HttpCache, Protocol.Abstractions and Engine.
- `touches` was wider than filed: also `HttpRequestOptions`, `HttpRequestOptionsMapping` and `CookieEngine`.
- 2026-12-23, lane 6: the three steps have not been run with a built Windows curl.exe; that waits for a decision on lanes running the built binary. A throwaway mock server for them is `handoff/web.cs` on branch `lane-work/lane-6` (`web <port> <log> h1 <user file>`; the user file holds ALICE, then BOB).

- 2026-12-23, lane 1: run on Windows with the curl built from 666875248c, against `web.cs` (from `lane-work/lane-6`) on 127.0.0.1:18640, `curl` being `dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj --`. `-s --cache-dir cc -c jar1 /login /me` printed `ck=sid=ALICE`; `-s --cache-dir cc /me` printed `ck=` and reached the server; after the user file changed to BOB, `-s --cache-dir cc -c jar2 /login /me` printed `ck=sid=BOB`; every run exit 0. With lane 6's Linux run above, the check holds on both platforms named.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c6aab178 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
