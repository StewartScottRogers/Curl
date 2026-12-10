---
id: BL-6625
title: Fix fitness finding STD-393: %{http_connect} is 000 after -L follows a redirect inside a reused CONNECT tunnel; curl keeps 200
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd393Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6625 â€” Fix fitness finding STD-393: %{http_connect} is 000 after -L follows a redirect inside a reused CONNECT tunnel; curl keeps 200

## Goal

STD-393 from the outside fitness review of 2026-12-10T1200 no longer reproduces: %{http_connect} is 000 after -L follows a redirect inside a reused CONNECT tunnel; curl keeps 200. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-393`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out with `-p` · **Platforms:** Windows, Linux
- **Mock proxy** on `127.0.0.1:PX`: answers CONNECT with `HTTP/1.1 200 Connection established` and relays to an HTTP server that answers `/redir` with `302`, `Location: /echo`, Content-Length, keep-alive. (Squid shows the same with `-p -L … /redirect/2` on go-httpbin.)
- **Repro:** `curl -sS -p -L -x http://127.0.0.1:PX "http://ok.example/redir?code=302&loc=/echo" -o out -w "[%{http_code} %{http_connect} %{num_connects}]\n"`
- **Expected** (System32, byo-curl 8.23.0): `[200 200 1]`. **Actual:** `[200 000 1]`.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs:56` (`HttpConnectCode = report.ProxyConnectResponseCode`): the follow-up request's report on the reused tunnel has no CONNECT code; carry the connection's CONNECT response code over.
- **Acceptance check:** the repro prints `[200 200 1]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[200 200 1]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd393Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 81094127 70174f91 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. http_connect kept across a redirect hop reusing the tunnel
