---
id: BL-6624
title: Fix fitness finding STD-391: %{method} is PUT or POST when the transfer fails before it starts; curl reports GET (regression from the STD-387 change)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd391Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6624 â€” Fix fitness finding STD-391: %{method} is PUT or POST when the transfer fails before it starts; curl reports GET (regression from the STD-387 change)

## Goal

STD-391 from the outside fitness review of 2026-12-10T1200 no longer reproduces: %{method} is PUT or POST when the transfer fails before it starts; curl reports GET (regression from the STD-387 change). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-391`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out · **Platforms:** Windows, Linux
- **Repro** (HTTP server on `127.0.0.1:P`; `nonexist.txt` does not exist; `small.txt` exists):
  - `curl -s -T nonexist.txt -w "%{method}/%{exitcode}\n" http://127.0.0.1:P/echo/`
  - `curl -s -F f=@nonexist.txt -w "%{method}/%{exitcode}\n" http://127.0.0.1:P/echo/`
  - `curl -s -T small.txt -w "%{method}/%{exitcode}\n" "http://a b/"`
- **Expected** (System32 curl 8.23.0, byo-curl 8.23.0): `GET/26`, `GET/26`, `GET/3`.
- **Actual:** `PUT/26`, `POST/26`, `PUT/3`.
- **Likely location:** `CurlCommandRunner.RequestMethodOf` in `Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs`. When no transfer was started, libcurl never set a method, so the fallback must stay GET; use the options-derived method only once a request was set up and then failed (connect or DNS failure, see STD-387).
- **Acceptance check:** the three repros print `GET/26`, `GET/26`, `GET/3`, while `curl -s -T small.txt http://127.0.0.1:1/ -w "%{method}/%{exitcode}\n"` prints `PUT/7`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the three repros print `GET/26`, `GET/26`, `GET/3`, while `curl -s -T small.txt http://127.0.0.1:1/ -w "%{method}/%{exitcode}\n"` prints `PUT/7`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd391Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: STD-387's fallback (RequestMethodOf) ran for every failure without a report method, so a transfer that failed before libcurl started its request printed the options' method. Fix: ReportWriteOutInfo now uses CurlCommandRunner.FailedRequestMethodOf. Rule measured with System32 curl 8.23.0: -d, -F, -I and -X set the method in the options, so they hold on every failure (POST/3, HEAD/3, FOO/3); an upload (-T) becomes PUT only as libcurl starts the request, so exit 1, 6, 7 and 67 print PUT while an upload whose URL is malformed (exit 3) prints GET even with -X; a transfer never performed because its -T or -F file cannot be opened (exit 26) prints -X's text, else GET. Test: Curl.Console.UnitTests/FitnessStd391Tests.cs (9 cases). For BL-6659/6645/6646: they change which report Method wins and the mail handlers' Method, and can keep FailedRequestMethodOf as the options fallback; STD-418 (%{scheme} empty on exit 67) is unrelated to it. Not covered here: ref prints PUT/7 for -T connect failures, which ours still prints GET for (BL-6659, report carries Method GET).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 029b34a8 5877c671 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. FailedRequestMethodOf reports GET for failures before libcurl starts the request
