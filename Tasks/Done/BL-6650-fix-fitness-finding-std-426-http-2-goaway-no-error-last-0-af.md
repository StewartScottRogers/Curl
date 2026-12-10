---
id: BL-6650
title: Fix fitness finding STD-426: HTTP/2 GOAWAY(NO_ERROR, last 0) after the response head, then a normal close: the port prints the Linux reset text; curl prints "Failure when receiving data from the peer"
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6650 â€” Fix fitness finding STD-426: HTTP/2 GOAWAY(NO_ERROR, last 0) after the response head, then a normal close: the port prints the Linux reset text; curl prints "Failure when receiving data from the peer"

## Goal

STD-426 from the outside fitness review of 2026-12-10T1200 no longer reproduces: HTTP/2 GOAWAY(NO_ERROR, last 0) after the response head, then a normal close: the port prints the Linux reset text; curl prints "Failure when receiving data from the peer". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-426`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2 · **Platforms:** Windows, Linux
- **Server:** the mock sends `:status 200`, `content-length: 20`, then GOAWAY(NO_ERROR, last_stream_id 0), waits 0.2 s, closes.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge "http://127.0.0.1:<p>/goaway?when=hdr&last=0&code=0" -o NUL -w "[%{http_code} %{exitcode}]\n"`
- **Expected** (curl 8.23.0; winget 8.18 on Windows): `curl: (56) Failure when receiving data from the peer`, `[200 56]`.
- **Actual:** `curl: (56) Recv failure: Connection reset by peer` (Linux errno wording, also on Windows), `[200 56]`.
- **Likely location:** `HttpTransferMessages.Http2GoAwayReceiveFailure`, used by `Http2StreamConnection.Refused` and `GoAwayFailure`.
- **Acceptance check:** the repro prints `Failure when receiving data from the peer`.

The review named no file that exists, so `touches` is empty; set it once the cause is found.

## Acceptance criteria

- [x] the repro prints `Failure when receiving data from the peer`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a GOAWAY(NO_ERROR, last 0) after the final head counted as a refusal, and `Http2StreamConnection.Refused` gave every GOAWAY refusal the reset text `Recv failure: Connection reset by peer`.
Fix: `Refused` uses that text only for a GOAWAY with an error code or one before the head; a NO_ERROR GOAWAY after the head gives `Failure when receiving data from the peer` (exit 56, 200 kept).
Test: `FitnessStd426Tests` in Curl.Original.Protocol.Http.UnitTests; whole project green (3158).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: ce2839f6 7a2e9792 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. a NO_ERROR GOAWAY after the head reports Failure when receiving data from the peer
