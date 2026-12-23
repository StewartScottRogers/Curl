---
id: BL-7009
title: Fix fitness finding STD-536: A GOAWAY with an error code before the response head fails a stream the server still completes
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7009 — Fix fitness finding STD-536: A GOAWAY with an error code before the response head fails a stream the server still completes

## Goal

Finding STD-536 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-536: A GOAWAY with an error code before the response head fails a stream the server still completes

- **Severity / confidence:** Medium / Confirmed. **Area:** HTTP/2. **Platform:** Windows and Linux; h2c, TLS and through an h2 proxy.
- **Set-up:** h2c mock. After the request on stream 1 it sends GOAWAY(last-stream-id 1, code 11 ENHANCE_YOUR_CALM), then HEADERS `:status 200`, then DATA `abcdef` with END_STREAM. Codes 1, 2 and 13 behave the same.
- **Repro:** `curl -sS -m 5 --http2-prior-knowledge -w "[%{http_code} %{exitcode}]\n" http://127.0.0.1:P/`
- **Expected:** `abcdef[200 0]`, exit 0.
- **Actual:** `[000 56]`, stderr `curl: (56) Recv failure: Connection reset by peer`.
- **Likely source:** `Http2StreamConnection.cs`, `GoAwayFailure`; `Http2Connection.cs`, `IsGoAwayFatal`.
- **Acceptance check:** the repro prints `abcdef[200 0]` for codes 1, 2, 11 and 13.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-536's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (PC reboot): work is on branch `factory/wip-BL-7009` (two commits, not on work/dark-factory). Measured curl 8.24.0 official Windows build (LibreSSL, nghttp2 1.72.0): GOAWAY(last 1, codes 1, 2, 11, 13) then head and body gives `abcdef[200 0]`; then close with no head gives exit 16, after the head 16, mid-body 18; GOAWAY alone, held open, times out (28). Git for Windows' curl 8.24.0 gives 56 instead. Done on the branch: `Http2Connection.EndsConnection` only when no stream is left open, `IsHeadReceived` removed, `GoAwayFailure` is exit 92 only, `FitnessStd536Tests` added, `Cgr272Tests` and `Std420GoAwayTests` updated. Checks: none passed yet. The only test run predated the source edits (they had first landed outside the worktree), so it showed the Http tests' 5 expected failures out of 3362. Not run: build and tests of both projects with the edits, conformance and Console consumers, Measure-CodeQuality, dotnet format, ADR-1722 (not written). Next: apply the branch, run those checks, write ADR-1722.

- 2026-12-22 (lane 3): fixed in `fix(http2): BL-7009 read on a stream an error GOAWAY covers` (was c61842e43f at push), ADR-1722. Cause: `Http2Connection.EndsConnection` ended the connection on an error GOAWAY while a covered stream had no head. On the previous code the new tests fail. Passed: Http2 401, Http 3319 run (44 skipped), Networking 6247, gRPC 255, DnsQuery 302, WebSocketExtendedConnect 79, Conformance.Extended 1749, Conformance 4710, Console 3890; both libraries inside the four gates. Not run: the repro against a published `curl` binary, and Linux (CI). `dotnet format` reports charset, final-newline and import-order errors in other, untouched files of the Http tests project.
- 2026-12-22 (lane 3): CI's quality gate (run 51224074808) found `Http2ProxyTunnelConnection.HandleFramePastCoveringGoAwayAsync` uncovered: since this fix the connection reads on past a GOAWAY that covers the CONNECT, so its catch never ran. Removed (`fix(networking): BL-7009`); Networking 6277 passed (34 skipped), library 0 failing members. Rechecked with the built `curl.exe` against curl 8.24.0: codes 1, 2, 11, 13, head-less and cut-off closes give the same exit, stdout and stderr; GOAWAY held open differs only in the timeout's milliseconds.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 84576956 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. PC reboot
- 2026-12-22: Backlog -> Doing. Criteria at claim: 84576956 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
