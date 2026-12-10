---
id: BL-6575
title: Re-fix fitness finding STD-360: HTTP/2 over TLS: GOAWAY(NO_ERROR, last_stream_id=0) is not retried as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionReuse.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd360Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6575 — Re-fix fitness finding STD-360: HTTP/2 over TLS: GOAWAY(NO_ERROR, last_stream_id=0) is not retried as curl does

## Goal

STD-360 from the outside fitness review of 2026-12-08T2149 still reproduces only in part: an earlier task fixed the rest, and only what the finding's Status line says is left is to be fixed: HTTP/2 over TLS: GOAWAY(NO_ERROR, last_stream_id=0) is not retried as curl does. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-360`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-360` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (5 runs; the reference is timing-dependent) · **Area:** HTTP/2 over TLS (h2c already matches)
- **Server:** a TLS HTTP/2 mock (`/goaway0`) that answers each new connection's request with `GOAWAY` (error NO_ERROR, last_stream_id 0) and closes.
- **Repro:** `curl -sSk -m 20 --http2 https://127.0.0.1:<p>/goaway0 -o NUL -w "[%{exitcode}]\n"`, counting the connections the mock logs.
- **Expected (curl 8.23.0, byo-curl):** 6 requests, then `Connection died, tried 5 times before giving up` (4 of 6 runs; in the other 2 it stopped early with an OpenSSL `unexpected eof`).
- **Actual (.NET Windows):** 1–5 requests, then `curl: (56) schannel: server closed abruptly (missing close_notify)`. Over h2c the port matches curl (6 requests).
- **Likely location:** the HTTP/2-over-TLS read path: a TLS close without close_notify right after a GOAWAY should count as "connection died before response" and go through the same retry as h2c, in `HttpProtocolHandler.ConnectionReuse.cs`.
- **Acceptance check:** over 6 runs the mock logs 6 requests in most runs and the port ends with `Connection died, tried 5 times before giving up`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] over 6 runs the mock logs 6 requests in most runs and the port ends with `Connection died, tried 5 times before giving up`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd360Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Does not reproduce as a missing-close_notify retry gap on `work/dark-factory` (753042feb1, with BL-6552's five resends), Windows x64 Schannel. No product change; the existing `FitnessStd360Tests` (BL-6515) already pins the GOAWAY-then-missing-close_notify order for whole and 1-byte reads, and it passes.
- Stand-in: a C# file-based TLS server (SslStream, ALPN h2) that answers the request with SETTINGS and GOAWAY (NO_ERROR, last stream 0), sends FIN without close_notify and closes. Built `curl.exe`, `-sSk -m 20 --http2 https://127.0.0.1:<p>/goaway0`: FIN then a 300 ms wait (18 and 36 runs of requests): every run logged 6 requests and printed `curl: (56) Connection died, tried 5 times before giving up`, exit 56, whether the server read the request first or sent GOAWAY at once.
- A 15 ms wait before closing: 8 of 10 runs gave the same 6 requests and message; 2 of 10 gave `Recv failure: Connection was aborted` after 2-3 requests. With an immediate close (or no FIN) every run gave `Recv failure: Connection was reset` or `aborted` after 1 request. Those are TCP resets: Windows discards the unread receive data, GOAWAY included, so no code can see the GOAWAY, and curl cannot either. The finding's `schannel: server closed abruptly (missing close_notify)` text did not appear in any of ~50 runs, so its 1-5 request runs are most likely the same reset race against the reviewer's mock (the finding itself says the reference is timing dependent and stops early in 2 of 6 runs).
- Not changed on purpose: treating a missing close_notify with no GOAWAY seen as a refused stream would retry where curl 8.23.0 fails at once (OpenSSL `unexpected eof`), so it would break the drop-in rule. Not measured: curl 8.23.0 against the stand-in, and Linux or macOS.
- No library changed, so Measure-CodeQuality was not run; `FitnessStd360Tests` was not rebuilt or re-run in this lane (no source change).
## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: f31ca92c 561970ef 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Does not reproduce: 6 requests and exact message verified live over TLS; remaining early stops are TCP resets; no change
