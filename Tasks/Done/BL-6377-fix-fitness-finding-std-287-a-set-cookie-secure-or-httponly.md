---
id: BL-6377
title: Fix fitness finding STD-287: a `Set-Cookie` `Secure` or `HttpOnly` attribute that carries a value is ignored, so a Secure cookie is sent over plain HTTP
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Cookies/Curl.Cookies.UnitLibrary/SetCookieParser.cs, Transfer/Cookies/Curl.Cookies.UnitTests/SetCookieSecureHttpOnlyValueTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6377 — Fix fitness finding STD-287: a `Set-Cookie` `Secure` or `HttpOnly` attribute that carries a value is ignored, so a Secure cookie is sent over plain HTTP

## Goal

STD-287 from the outside fitness review of 2026-12-04T2128 no longer reproduces: a `Set-Cookie` `Secure` or `HttpOnly` attribute that carries a value is ignored, so a Secure cookie is sent over plain HTTP. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-287`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High (security weakening: a Secure cookie leaks over cleartext) · **Confidence:** Confirmed (reviewer: Windows 2 runs, Linux 1; re-verified independently with a second server) · **Area:** cookies; a curl 8.23.0 change ("cookie: accept and ignore values for 'secure' and 'httponly'")
- **Server (any of):** wiremock `wiremock/wiremock:3.13.2-alpine --https-port 8443` with HTTP on `127.0.0.1:39345`, HTTPS on `127.0.0.1:39346`, mapping `GET /setsec` → header `Set-Cookie: sid=SECRET; Secure=1; Path=/` and `GET /show` → body `cookie={{request.headers.Cookie}}` (response-template); or a ~15-line Python `http.server` pair (HTTPS port answering `/set` with `Set-Cookie: sid=SECRET; Secure=1; Path=/` and `Set-Cookie: h=1; HttpOnly=yes; Path=/`, HTTP port echoing the `Cookie` header).
- **Repro:** `curl -s -k --ssl-no-revoke -c jar --resolve w.test:39346:127.0.0.1 https://w.test:39346/setsec -o NUL --next -b jar --resolve w.test:39345:127.0.0.1 http://w.test:39345/show` (use a non-localhost name: curl treats `localhost` as a secure context and sends Secure cookies there over HTTP).
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0):** prints `cookie=` (no Secure cookie over HTTP). The jar line is `w.test FALSE / TRUE 0 sid SECRET`; `HttpOnly=yes` produces a `#HttpOnly_w.test …` line.
- **Actual (.NET, Windows and Linux):** prints `cookie=sid=SECRET`; the jar has `FALSE` in the secure column; `HttpOnly=yes` / `HttpOnly=1` and `Secure=` (empty value) are dropped too. Git for Windows curl 8.22.0 behaves like the port: this 8.23.0 change was missed in the retarget (ADR-1528).
- **Likely location:** `Transfer/Cookies/Curl.Cookies.UnitLibrary/SetCookieParser.cs`, around lines 390–392: `secure` and `httponly` are flags only when `part.BlankBeforeEquals`; treat them as flags whatever value follows `=`.
- **Acceptance check:** the repro prints `cookie=`, and `-c -` shows `TRUE` in the secure column and a `#HttpOnly_` prefix for `Secure=yes` and `HttpOnly=1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `cookie=`, and `-c -` shows `TRUE` in the secure column and a `#HttpOnly_` prefix for `Secure=yes` and `HttpOnly=1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Cookies/Curl.Cookies.UnitTests/SetCookieSecureHttpOnlyValueTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: f67defc0 cac0f43e 06ae493a efc6e1b7.
- 2026-12-04: Doing -> Done. Secure/HttpOnly with a value (or empty) are flags, as curl 8.23.0
