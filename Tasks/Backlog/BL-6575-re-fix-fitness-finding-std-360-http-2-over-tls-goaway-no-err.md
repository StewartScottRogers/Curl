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
completed:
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

- [ ] over 6 runs the mock logs 6 requests in most runs and the port ends with `Connection died, tried 5 times before giving up`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd360Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
