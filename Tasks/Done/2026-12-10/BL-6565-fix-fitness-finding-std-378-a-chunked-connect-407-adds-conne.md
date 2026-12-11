---
id: BL-6565
title: Fix fitness finding STD-378: a chunked CONNECT 407 adds * CONNECT responded chunked to -v; curl 8.23.0 prints no such line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd378Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6565 — Fix fitness finding STD-378: a chunked CONNECT 407 adds * CONNECT responded chunked to -v; curl 8.23.0 prints no such line

## Goal

STD-378 from the outside fitness review of 2026-12-08T2149 no longer reproduces: a chunked CONNECT 407 adds * CONNECT responded chunked to -v; curl 8.23.0 prints no such line. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-378`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (`-v` text) · **Confidence:** Confirmed · **Area:** HTTP proxy CONNECT
- **Mock proxy:** answers the unauthenticated CONNECT with `HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm="p"\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n0\r\n\r\n`.
- **Repro:** `curl -v -sS -m 8 -p -x http://127.0.0.1:P -U a:b --proxy-anyauth http://chunk407.example/ -o NUL`
- **Expected (System32 and byo-curl 8.23.0):** after `< Transfer-Encoding: chunked` and `<`, the lines `* Ignore chunked response-body` and `* chunk reading DONE`. Only the Git for Windows 8.22 Debug build prints `CONNECT responded chunked`.
- **Actual (.NET):** an extra `* CONNECT responded chunked` line before `* Ignore chunked response-body`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs` (`RespondedChunked`, line 43).
- **Acceptance check:** the repro's `-v` has no `CONNECT responded chunked` line.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro's `-v` has no `CONNECT responded chunked` line.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd378Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: ConnectTunnelVerboseLines wrote `* CONNECT responded chunked` (BL-1144, measured on curl 8.21.0) after a non-2xx chunked Transfer-Encoding line; 8.23.0 does not. Fix: removed the line, its constant and helper. Tests: replaced the old pinning test in ConnectTunnelVerboseLinesTests with FitnessStd378Tests (no line for 407/403/101); updated the chunked-407 transcript in TcpConnectorTests.ProxyAuthVerbose. Networking fast tests green (5608). Not verified against live 8.23.0 (finding supplies its output). No ADR (ADR-1577 unused).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: bd8b63b4 e38ccbec 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Removed CONNECT responded chunked -v line (STD-378)
