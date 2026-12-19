---
id: BL-6894
title: Fix fitness finding STD-476: CONNECT 407 with a Content-Length body cut short by the proxy: the port exits 7; curl exits 56 "Proxy CONNECT aborted"
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6894 — Fix fitness finding STD-476: CONNECT 407 with a Content-Length body cut short by the proxy: the port exits 7; curl exits 56 "Proxy CONNECT aborted"

## Goal

STD-476 from the outside fitness review of 2026-12-18T1524 no longer reproduces: CONNECT 407 with a Content-Length body cut short by the proxy: the port exits 7; curl exits 56 "Proxy CONNECT aborted". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** HTTP proxy CONNECT · **Platform:** Windows, Linux
- **Server:** a mock proxy answering a CONNECT with `HTTP/1.1 407 P\r\nContent-Length: 10000\r\n\r\nabc` and then closing.
- **Repro:** `curl -sS -p -x http://127.0.0.1:PX -m 2 -w "[%{http_code} %{http_connect} %{num_connects} %{exitcode}]" http://h.example/`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** `curl: (56) Proxy CONNECT aborted`, `[000 407 1 56]`.
- **Actual:** `curl: (7) CONNECT tunnel failed, response 407`, `[000 407 1 7]`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs`, `DiscardBodyAsync`: its result for a body cut short is mapped to the 407 refusal instead of the abort.
- **Acceptance check:** the repro prints `curl: (56) Proxy CONNECT aborted` and `[000 407 1 56]`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured curlimages/curl:8.24.0 via Record-CurlExchange.ps1: `[000 407 1 56]`, `curl: (56) Proxy CONNECT aborted`; -v adds `* Ignore 10000 bytes of response-body` then `* Proxy CONNECT aborted`. Cause: GiveUpOnUnanswered407Async ignored DiscardBodyAsync result. Fix: cut-short body returns exit 56; failures from the challenge step now carry the 407 status and tcp-connected flag. Tests: Networking.UnitTests 5890 passed, 0 failed; Measure-CodeQuality -Library Curl.Networking.UnitLibrary: 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Cut-short 407 Content-Length body now exits 56 Proxy CONNECT aborted, carrying 407 and the connection count; measured against curl 8.24.0.
