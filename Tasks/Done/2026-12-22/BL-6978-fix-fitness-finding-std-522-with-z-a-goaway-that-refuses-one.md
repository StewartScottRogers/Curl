---
id: BL-6978
title: Fix fitness finding STD-522: With `-Z`, a GOAWAY that refuses one HTTP/2 stream aborts every stream on the connection and leaves truncated files
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs, Wire/Http2/Curl.Http2.UnitLibrary/Http2GoAwayException.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/ReceivedFrame.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6978 — Fix fitness finding STD-522: With `-Z`, a GOAWAY that refuses one HTTP/2 stream aborts every stream on the connection and leaves truncated files

## Goal

Finding STD-522 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-522: With `-Z`, a GOAWAY that refuses one HTTP/2 stream aborts every stream on the connection and leaves truncated files

- **Severity / confidence:** High / Confirmed. **Area:** HTTP/2 multiplexing. **Platform:** Windows and Linux, h2c and TLS.
- **Set-up:** `nginx:1.30.8-alpine`, `f.bin` of 300000 bytes, and this server block:
  `server { listen P ssl; http2 on; ssl_certificate cert.pem; ssl_certificate_key key.pem; keepalive_requests 5; limit_rate 200k; root /srv; }`
- **Repro:** `curl -sSk -m 20 -Z --no-progress-meter "https://127.0.0.1:P/f.bin?[1-10]" -o "out#1" -w "%{exitcode}:%{size_download}\n"`
- **Expected (curl 8.24.0):** ten times `0:300000`. Seen in 3 of 3 Windows runs and 2 of 2 Linux runs.
- **Actual:**
  - Windows, 3 of 3 runs: eight times `18:32768`, twice `0:300000`, stderr `curl: (18) Transferred a partial file`.
  - Linux, 2 of 2 runs: 8 and 4 of the 10 files truncated.
- **Default nginx is affected too** (`keepalive_requests` 1000, no rate limit, 1100 URLs). curl never failed in 5 runs.
  - Port on Windows: 27 truncated files in one of 2 runs.
  - Port on Linux: 1, 3 and 37 failed transfers in 3 runs, exits 18 and 16.
- **Mock detail:** with GOAWAY last-stream-id 3 while streams 1, 3 and 5 are active, curl finishes 1 and 3 and fails only 5. The port fails all three.
- **Likely source:** `Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs`, `ReceiveGoAway` / `IsGoAwayFatal`. It throws `Http2GoAwayException` for the connection if any open stream is above the last ID. `Http2Session.cs` appears to pass that on to every stream.
- **Acceptance check:** the repro prints ten times `0:300000` in 5 consecutive runs on both platforms. All files match `f.bin`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-522's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: `Http2Connection` threw one `Http2GoAwayException` whether the GOAWAY refused a stream or ended the connection, and `Http2Session` kept it as the connection's failure, so every stream failed. Now the frame layer forgets only the streams above the last stream ID and says with `EndsConnection` whether the rest can go on; the session hands the GOAWAY to the refused streams, which retry as before (ADR-0900). An error GOAWAY before a covered stream's head still ends the connection (BL-7009).
- Two races closed too: a write on a stream refused by a GOAWAY another stream read, and a request started on a shared connection after its GOAWAY (it failed with exit 16), are both retried.
- Tests: `Std522GoAwayTests`, `FitnessStd522Tests` (failing before the fix). `Measure-CodeQuality.ps1` on both libraries: 0 failing members.
- Measured with `nginx:1.30.8-alpine`, files compared with `f.bin` by hash. Finding's set-up, TLS: before, 7 and 5 of 10 files truncated on Windows and 4 of 10 twice on Linux; after, ten times `0:300000` in 5 of 5 runs on Windows and 5 of 5 on Linux (the built `curl.dll` in `dotnet/sdk:10.0`). h2c: 3 of 3 on Windows. Default nginx, 1100 URLs: 3 of 3 on each. curl 8.24.0 on Windows: ten times `0:300000` too.

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: 26659f06 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. A GOAWAY fails only the streams it refuses (07c415bbbf). CI run 50991033337 (07c415bbbf) passed build, tests (Windows, Linux, macOS) and quality.
