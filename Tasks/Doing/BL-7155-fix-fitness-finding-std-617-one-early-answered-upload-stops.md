---
id: BL-7155
title: Fix fitness finding STD-617: One early-answered upload stops a whole `-Z` run over HTTP/2 with exit 2
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7155 — Fix fitness finding STD-617: One early-answered upload stops a whole `-Z` run over HTTP/2 with exit 2

## Goal

Finding STD-617 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-617 [High] (new): One early-answered upload stops a whole `-Z` run over HTTP/2 with exit 2

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** High / Confirmed. **Area:** HTTP/2, `-Z`. **Platforms:** Windows, Linux.
- **Set-up:** nginx 1.30.8 with `http2 on`, TLS on P, serving a static file `s.bin`. It answers POST and PUT with 405 before reading the body. `f` is a 3,000,000-byte file.
- **Repro:** `curl -sSk -m 20 -Z --no-progress-meter --http2 -w "%{http_code}/%{exitcode} " --data-binary @f -o "o#1" "https://127.0.0.1:P/s.bin?[1-5]"`
- **Expected:** five results, normally `405/0`, exit 0. curl sometimes ends one stream with 92 `STREAM_CLOSED`, but the others still finish.
- **Actual:** `curl: (2) HTTP/2 stream N is not open.`, exit 2, with 0 to 4 of the 5 result lines.

| Failing runs out of 8 | `--data-binary` | `-T` | `-F` |
|---|---|---|---|
| Windows, TLS | 6 | 7 | 1 |
| Windows, h2c | 4 | 7 | 4 |
| Linux, TLS | 6 | 7 | 6 |
| Linux, h2c | 6 | 7 | 8 |

- **Other cases:**
  - Also seen with 404 and 400 answers, with Caddy and go-httpbin, and through an Envoy HTTP/2 proxy.
  - One rejected `-T` beside four good 20 MB downloads stopped everything, with no file completed, in 1 of 10 runs on each platform.
  - Without `-Z` there is no fault.
- **Likely source:** `Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs:969` throws `InvalidOperationException` when a write reaches a stream the server has closed. `Http2Session.cs` or `Http2StreamConnection.cs` lets it escape.
- **Acceptance check:** 20 runs of the repro each print five result lines and never exit 2.
- **Second check by the orchestrator:** reproduced on Windows (exit 2 in 4 of 8 runs) and Linux (5 of 8); official curl 8.24.0 on Windows 0 of 8.

## Acceptance criteria

- [x] STD-617's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- The finding itself no longer reproduced at 7db7d35449: BL-7065 (199f4d33aa) had fixed it. 236 runs of the repro against a mock that
  answers 405 before the body (RST_STREAM at once, at the first DATA, or never; TLS and h2c; `--data-binary`, `-T`, `-F`) never
  exited 2; 5 hung with BL-7156's cause.
- A second way to the same end was found: when one transfer read a frame that failed the whole connection, another's upload got
  `InvalidOperationException` and the run ended with exit 2 (3 of 10 runs over h2c). Fixed in bd46570f0a: the write fails its own transfer
  with that error, exit 16, as curl 8.24.0 does.
- After: 240 early-answer runs, all five results each, exit 0; 120 bad-frame runs, all five results each, exit 16.
- Linux check, 2026-12-23: the linux-x64 build (published self-contained, not native AOT) in WSL Ubuntu against the C# mock on loopback, 20 runs of the
  repro each for TLS and h2c with RST_STREAM at once, at the first DATA, and never. All 120 runs printed five `405/0` results and exited 0; none exited 2.
- Not measured: nginx.
- Handoff 2026-12-23 17:25, before a reboot: the Linux check above is done and holds. Nothing is untested but nginx. Next step: push this file with BL-7238 to BL-7240, which are on lane-work/lane-7.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 6294a86d be179a8f 06ae493a c271975f efc6e1b7.
