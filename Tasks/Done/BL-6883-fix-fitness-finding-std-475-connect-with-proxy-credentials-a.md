---
id: BL-6883
title: Fix fitness finding STD-475: CONNECT with proxy credentials: a 407 whose body keeps arriving is drained until `-m` (exit 28); curl gives up at once with exit 7
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
#  — Fix fitness finding STD-475: CONNECT with proxy credentials: a 407 whose body keeps arriving is drained until `-m` (exit 28); curl gives up at once with exit 7

## Goal

STD-475 from the outside fitness review of 2026-12-18T1524 no longer reproduces: CONNECT with proxy credentials: a 407 whose body keeps arriving is drained until `-m` (exit 28); curl gives up at once with exit 7. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** HTTP proxy CONNECT · **Platform:** Windows, Linux
- **Server:** a mock proxy answering a CONNECT with `HTTP/1.1 407 Proxy Auth\r\nProxy-Authenticate: Basic realm="p"\r\nContent-Length: 100000\r\n\r\n`, then 10 bytes every 0.5 s.
- **Repro:**
  1. `curl -sS -p -x http://127.0.0.1:PX -U a:b -m 20 -o /dev/null -w "[%{http_connect} %{exitcode} %{time_total}]\n" http://slow407.example/`
  2. The same without `-U`, with `-m 2`.
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** 1: `curl: (7) CONNECT tunnel failed, response 407` and `[407 7 0.0016]`, at once. 2: exit 28 with `%{http_connect}` = 407.
- **Actual:** 1: `curl: (28) Connection timed out after 20002 milliseconds` and `[000 28 20.0…]`; without `-m` the port waits until the proxy ends the body. 2: exit 28 but `%{http_connect}` = `000`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs` (`DiscardRejectedBodyAsync` → `HttpProxyTunnel.DiscardBodyAsync`): it drains the body even when no further auth round will follow, and the 407 is not kept when the drain times out.
- **Acceptance check:** repro 1 prints `[407 7 …]` in well under 1 s; repro 2 prints `[407 28]`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-18: body replaced with STD-475's verbatim finding; the filer had pasted STD-476's (BL-6894).
- Fix: an unanswered 407 to a CONNECT that sent credentials no longer reads its Content-Length body (exit 7 at once); a cancellation while reading an unanswered 407 body carries the 407 and the open connection (exit 28 keeps %{http_connect} 407). Tests in FitnessStd395Tests.cs; Networking 5869 pass; Measure-CodeQuality Curl.Networking.UnitLibrary 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. STD-475 fixed and gated
