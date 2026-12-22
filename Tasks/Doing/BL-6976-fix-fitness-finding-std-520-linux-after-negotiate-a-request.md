---
id: BL-6976
title: Fix fitness finding STD-520: Linux: after Negotiate, a request with no credentials or other credentials reuses the authenticated connection
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/PooledConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PoolEntry.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6976 — Fix fitness finding STD-520: Linux: after Negotiate, a request with no credentials or other credentials reuses the authenticated connection

## Goal

Finding STD-520 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-520: Linux: after Negotiate, a request with no credentials or other credentials reuses the authenticated connection

- **Severity:** High (security: a request runs as the wrong identity). **Confidence:** Confirmed (real Apache; `byo-curl` 8.24.0 and `curlimages/curl` 8.24.0, and `byo-curl` 8.23.0). **Area:** HTTP Negotiate, connection reuse. **Platform:** Linux.
- **Server:** `curlreview/krb5-kdc:1` with `curlreview/apache-gssapi:1`, where `/both/` has `GssapiConnectionBound On`; after `kinit test`.
- **Repro:** with `U=http://web.test.local/both/hello.txt`:
  1. `curl -sS --negotiate -u : $U -w "%{http_code} %{num_connects}\n" --next -sS $U -o /dev/null -w "%{http_code} %{num_connects}\n"`
  2. The second request with `-u a:b`.
  3. The second request with `--negotiate -u x:`.
- **Expected:** the second request opens a new connection: (1) `401 1`, (2) `401 1`, (3) `200 1`.
- **Actual:** the second request reuses the first connection: (1) **`200 0`**, so protected content is served to a request that carries no credentials; (2) `401 0`; (3) `200 0`. Requests with the same credentials reuse in all builds, which is correct.
- **Likely source:** `PooledConnection.cs` and `PoolEntry.cs` (no credential match for Negotiate connections). ADR-1674 names this gap ("Not done here", test4702).
- **Acceptance check:** the repros print `401 1`, `401 1` and `200 1`. Two requests that both use `--negotiate -u :` still share one connection.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-520's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: 744ee9e7 be179a8f 06ae493a c271975f efc6e1b7.
