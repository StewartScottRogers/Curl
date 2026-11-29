---
id: BL-6114
title: Fix fitness finding STD-241: a corrupt or trailing-junk zstd body in a chunked response gives the generic error text
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6114 — Fix fitness finding STD-241: a corrupt or trailing-junk zstd body in a chunked response gives the generic error text

## Goal

STD-241 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: a corrupt or trailing-junk zstd body in a chunked response gives the generic error text. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 2 variants) · **Area:** HTTP `--compressed` (zstd), both platforms.
- **Mock server:** `/enc?t=zstd&garbage=1&chunked=1` sends a zstd body with garbage after byte 10 using chunked transfer encoding; `trail=1` appends junk after the frame instead.
- **Repro:** `curl -sS --compressed -o o.txt "http://127.0.0.1:24785/enc?t=zstd&garbage=1&chunked=1"` (and `…t=zstd&trail=1&chunked=1`).
- **Expected (REF 8.22 and REF2):** `curl: (61) Failed reading the chunked-encoded stream`, exit 61; the first leaves no `o.txt`, the second 900 bytes.
- **Actual (.NET):** `curl: (61) Unrecognized or bad HTTP Content or Transfer-Encoding`; exit code and files match. Non-chunked zstd matches.
- **Likely location:** `Curl.Original.Protocol.Http.UnitLibrary/HttpResponseBodyReader.cs`, `WriteChunkDataAsync`, remaps only `ReceivedDataWriteFailed`; curl uses the chunked message for any decoder error that set no message of its own (zstd), while zlib keeps its own message.
- **Acceptance check:** the first repro prints `curl: (61) Failed reading the chunked-encoded stream`.

## Acceptance criteria

- [ ] the first repro prints `curl: (61) Failed reading the chunked-encoded stream`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: fa1d78ae 69116afe 3d836d5e.
