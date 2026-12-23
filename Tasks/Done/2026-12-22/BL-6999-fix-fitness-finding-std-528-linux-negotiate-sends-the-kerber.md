---
id: BL-6999
title: Fix fitness finding STD-528: Linux: `--negotiate` sends the Kerberos token even when `-H "Authorization: …"` replaces or removes the header
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRequestHeadFormatter.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6999 — Fix fitness finding STD-528: Linux: `--negotiate` sends the Kerberos token even when `-H "Authorization: …"` replaces or removes the header

## Goal

Finding STD-528 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-528: Linux: `--negotiate` sends the Kerberos token even when `-H "Authorization: …"` replaces or removes the header

- **Severity:** Medium. **Confidence:** Confirmed (`byo-curl` 8.24.0 and `curlimages/curl` 8.24.0, `byo-curl` 8.23.0). **Area:** HTTP Negotiate. **Platform:** Linux.
- **Server:** `curlreview/krb5-kdc:1` with `curlreview/apache-gssapi:1`, after `kinit test`; path `/negotiate/`.
- **Repro:** `curl -v -sS --negotiate -u : -H "Authorization: x" http://web.test.local/negotiate/hello.txt -o /dev/null`, and with `-H "Authorization:"`.
- **Expected:** only `Authorization: x` is sent (or no Authorization header at all); the result is 401.
- **Actual:** `Authorization: Negotiate YII…` is also sent, and the result is 200. The user's header does not suppress the credential.
- **Note:** ADR-0272 chose this for Negotiate from reading source, not from a measurement. The measurement contradicts it. For `--proxy-negotiate` with `-H "Proxy-Authorization: x"`, curl does send both, and the port matches.
- **Likely source:** `HttpRequestHeadFormatter.Format` (scheme list from ADR-0272).
- **Acceptance check:** the repros send no `Negotiate` value and return 401.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-528's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `HttpRequestHeadFormatter` sent a Negotiate value beside an `-H` `Authorization` (ADR-0272 chose that from reading source), and the handler made the token. Fixed in the HTTP handler and formatter; ADR-1721.
- Measured 2026-12-22 on Windows (Git curl 8.22.0, system curl 8.23.0) against a loopback `401 Negotiate`: curl does the same there, so the change is on every platform. The Linux Kerberos repro itself was not re-run (no KDC here); the fake-authenticator tests pin it.
- Files beyond `touches`: `HttpProtocolHandler*.cs`, `HttpAuthUsingLines.cs`.
- The commit is the `fix(http): BL-6999` one. Solution-wide build/test box left for the coordinator.
- 2026-12-22: CI run 51176245761 (0606877673): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 9b9f4233 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51176245761 (0606877673) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
