---
id: BL-6998
title: Fix fitness finding STD-527: Linux: Negotiate failures are missed on a comma-joined challenge and on a proxy connection; one case loops 50 times and exits 47
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiatePersistence.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/HttpNegotiateConnectionState.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6998 — Fix fitness finding STD-527: Linux: Negotiate failures are missed on a comma-joined challenge and on a proxy connection; one case loops 50 times and exits 47

## Goal

Finding STD-527 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-527: Linux: Negotiate failures are missed on a comma-joined challenge and on a proxy connection; one case loops 50 times and exits 47

- **Severity:** Medium. **Confidence:** Confirmed (several runs; every `--proxy-negotiate` mode I tried). **Area:** HTTP Negotiate. **Platform:** Linux.
- **Server:** a keep-alive mock that always answers 401 (407 as a proxy) with a configurable header; a KDC and a ticket for `HTTP/web.test.local`.
- **Repro:**
  1. Header `WWW-Authenticate: Basic realm="x", Negotiate`: `curl -sS --negotiate -u : http://web.test.local:P/ http://web.test.local:P/ -w "%{http_code} %{num_connects} %{exitcode}\n"`
  2. As a plain HTTP proxy with `Proxy-Authenticate: Negotiate`, or `Negotiate oQcwBaADCgEC`: `curl -sS -x http://web.test.local:P --proxy-negotiate -U : http://t.test/ http://t.test/ -w "%{http_code} %{num_connects}\n"`
  3. The same proxy with `-v -p`.
- **Expected (`curlimages/curl` 8.24.0; `byo-curl` 8.24.0 also for repro 1):**
  - (1) `Negotiate failed after a token was sent, closing connection`; both URLs give `401 1 0`.
  - (2) `407 1` twice.
  - (3) `* Proxy auth using Negotiate with user ''`, then the `Negotiate failed after a token was sent, closing connection` line.
- **Actual:**
  - (1) No closing line. The second URL is requested about 50 times on the same connection and ends `curl: (47) Maximum (50) redirects followed`, exit 47.
  - (2) `407 1`, then `407 0`: the connection is reused.
  - (3) Both lines are missing, and `* Ignore N bytes of response-body` appears instead.
- **Likely source:** `HttpProtocolHandler.NegotiatePersistence.cs` (`ReadNegotiateChallenge` reads only a header that starts with `Negotiate`, and handles only the origin). The proxy and CONNECT paths do not use `HttpNegotiateConnectionState`.
- **Acceptance check:** repro 1 sends two requests and exits 0; repro 2 prints `407 1` twice; repro 3 shows both lines.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-527's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

2026-12-22, lane 5. Reproduced, then fixed (ADR-1707).

Cause: the challenge was Negotiate's only when the header value started with `Negotiate`, and nothing tracked a
token sent to a proxy, on a forwarded request or a CONNECT.

Expected values from the finding: the closing line, `401 1 0` / `407 1` per URL, `Proxy auth using Negotiate with
user ''`, no `Ignore` line on the refused CONNECT.
Measured here with `curlimages/curl:8.24.0`, an MIT KDC and a mock refusing every request: the line order (before the
header for a 401 and a forwarded 407, after it for a CONNECT), the GSS line before it, the comma-joined and rejected
token cases for all three paths, exit 7 `CONNECT tunnel failed, response 407`, the `-f` results, and `Proxy auth
using Negotiate` for a context that made no token. The port, run on Linux against the same mocks, matched on every
case except the CONNECT with no ticket (BL-7103). The proxy state across requests is BL-7104. A token followed by
more challenges on one line (`Negotiate abc, Basic`) is still stepped with `abc` alone; curl decodes the rest of the
line. That is read from curl's source, not measured.


Checks (the fix commit is the one with subject `fix(http): BL-6998 ...`). UnitTests after the last rebase: Networking 6208 passed (34
skipped), Http 3302 (44 skipped), Abstractions 2117 (14 skipped). Curl.Console 3850 and Conformance 4694 passed
before the rebase and before a behaviour-preserving split of `AnswerProxyChallengeAsync`. Format check clean on the
six changed projects. Quality gates were measured on the three changed libraries from their own UnitTests' coverage
only: every member this task changed is inside them; the members still listed are untouched and covered by other
projects' tests. The full merged run was stopped for a PC reboot and is left to CI's quality job, so the gates box
stays unticked, as does the solution-wide build/test box. Repro 1-3 were run against the built port on Linux before
the rebase, not re-run after it.
- 2026-12-22: CI run 51168249836 (18a2f634ab): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: ccb4d2ec be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51168249836 (18a2f634ab) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
