---
id: BL-6627
title: Fix fitness finding STD-395: -v lacks * Ignore 3 bytes of response-body for a CONNECT 407 that is not retried
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd395Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6627 â€” Fix fitness finding STD-395: -v lacks * Ignore 3 bytes of response-body for a CONNECT 407 that is not retried

## Goal

STD-395 from the outside fitness review of 2026-12-10T1200 no longer reproduces: -v lacks * Ignore 3 bytes of response-body for a CONNECT 407 that is not retried. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-395`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP proxy CONNECT · **Platforms:** Windows, Linux
- **Mock proxy:** answers CONNECT with `HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm="p"\r\nContent-Length: 3\r\n\r\nabc`; one variant adds `Connection: close`, the other stays keep-alive.
- **Repro** (no `-U`): `curl -v -sS -m 8 -p -x http://127.0.0.1:PX http://ka407.example/echo -o out`
- **Expected** (System32, byo-curl 8.23.0): `* Ignore 3 bytes of response-body` before `* CONNECT tunnel failed, response 407`.
- **Actual:** no Ignore line; exit 7 is correct. With `-U a:b --proxy-anyauth` the line does appear (the STD-377 fix).
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.ReportIgnoredBody` is reached only on the retry path of `HttpProxyTunnel.cs`; call it whenever a 407 body is read or skipped.
- **Acceptance check:** `-v` of the repro has the Ignore line for both variants.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] `-v` of the repro has the Ignore line for both variants.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd395Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: GiveUpOnUnanswered407Async (TcpConnector.ProxyChallenge.cs) discarded a chunked body but never reported a Content-Length body, so only the retry paths said "Ignore n bytes of response-body". Fix: it reports it (via ConnectTunnelVerboseLines.ReportIgnoredBody) before the tunnel fails. Test: FitnessStd395Tests (keep-alive and closing variants). Expected text taken from the finding (curl 8.23.0), already pinned by STD-377 on the retry path.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: f2aa4328 3d210cc5 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. unanswered 407 now reports Ignore n bytes of response-body
