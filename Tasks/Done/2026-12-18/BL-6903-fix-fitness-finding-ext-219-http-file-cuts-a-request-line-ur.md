---
id: BL-6903
title: Fix fitness finding EXT-219: --http-file cuts a request-line URL at the space inside {{$processEnv NAME}}
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitLibrary/HttpFileParser.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6903 — Fix fitness finding EXT-219: --http-file cuts a request-line URL at the space inside {{$processEnv NAME}}

## Goal

EXT-219 no longer reproduces: variables, including {{$processEnv NAME}}, work inside an --http-file request-line URL.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

Medium.

The finding(s), verbatim:

### EXT-219: `--http-file` cuts a request-line URL at the space inside `{{$processEnv NAME}}` and fails with exit 3

- **Severity:** Medium · **Confidence:** Confirmed (Windows ×2, Linux ×1) · **Area:** `--http-file` · **Platform:** Windows, Linux
- **Server:** any HTTP server that echoes the request line.
- **Repro:** `t3.http` holding these lines:
  ```
  ### h
  GET http://127.0.0.1:P/echo/h
  X-E: {{$processEnv R6VAR}}

  ### u
  GET http://127.0.0.1:P/echo/u?e={{$processEnv R6VAR}} HTTP/1.1
  ```
  then `R6VAR=envval curl -sS --http-file t3.http` (on Windows `set R6VAR=envval` first).
- **Expected:** `--extended-help`: "Runs the requests in a Visual Studio / VS Code REST Client .http file, with file variables, {{$processEnv}} …". In the REST Client, variables work in the URL as well as in headers, so the second request goes to `/echo/u?e=envval`.
- **Actual:** the header form works (the first request carries `X-E: envval`). The second request is never sent: `curl: (3) nested brace in position 34: http://127.0.0.1:P/echo/u?e={{$processEnv`, exit 3.
- **Likely location:** `Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitLibrary/HttpFileParser.cs:103`, `ReadRequestLine`: `line.Split(' ', …)` runs before variable substitution. Substitute first, or split only on the method and a trailing `HTTP/x` token.
- **Acceptance check:** the repro's second request arrives as `GET /echo/u?e=envval`, and the command exits 0.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-219 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 820635ed 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Request-line split now ignores spaces inside {{ }} references; unit test pins EXT-219; gates pass
