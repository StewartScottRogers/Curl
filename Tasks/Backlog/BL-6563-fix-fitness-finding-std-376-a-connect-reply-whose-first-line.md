---
id: BL-6563
title: Fix fitness finding STD-376: a CONNECT reply whose first line is not a valid HTTP status line exits 7 or 56; curl 8.23.0 exits 8 Invalid response header
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd376Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6563 — Fix fitness finding STD-376: a CONNECT reply whose first line is not a valid HTTP status line exits 7 or 56; curl 8.23.0 exits 8 Invalid response header

## Goal

STD-376 from the outside fitness review of 2026-12-08T2149 no longer reproduces: a CONNECT reply whose first line is not a valid HTTP status line exits 7 or 56; curl 8.23.0 exits 8 Invalid response header. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-376`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (both builds; WSL 8.18 behaves like the port, byo-curl 8.23.0 agrees with System32) · **Area:** HTTP proxy CONNECT
- **Mock proxy:** answers CONNECT with one of: (a) `SSH-2.0-OpenSSH\r\n` then close; (b) `garbage line\r\n\r\n`; (c) `HTTP/2 200\r\n\r\n`; (d) `HTTP/0.9 200 OK\r\n\r\n`; (e) `HTTP/1.1 2000 OK\r\n\r\n`.
- **Repro:** `curl -sS -m 8 -p -x http://127.0.0.1:P http://garbage.example/ -o NUL -w "[%{http_connect} %{exitcode}]\n"`
- **Expected (System32 curl 8.23.0):** `curl: (8) Invalid response header`, `[000 8]` for every mode; with `-v`, `< SSH-2.0-OpenSSH` then `* Invalid response header`.
- **Actual (.NET):** (a) `curl: (56) Proxy CONNECT aborted`, `[000 56]`; (b)–(e) `curl: (7) CONNECT tunnel failed, response 0`, `[000 7]`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs` (`ParseStatusCode`, and the `Failed("Proxy CONNECT aborted")` path around lines 215–222).
- **Acceptance check:** all five modes print `curl: (8) Invalid response header` and `[000 8]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] all five modes print `curl: (8) Invalid response header` and `[000 8]`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd376Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
