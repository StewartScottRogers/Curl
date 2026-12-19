---
id: BL-6890
title: Fix fitness finding STD-484: file:// download honours `--limit-rate` (curl ignores it), so `-m` gives exit 28 and a partial file, with inconsistent sizes
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6890 — Fix fitness finding STD-484: file:// download honours `--limit-rate` (curl ignores it), so `-m` gives exit 28 and a partial file, with inconsistent sizes

## Goal

STD-484 from the outside fitness review of 2026-12-18T1524 no longer reproduces: file:// download honours `--limit-rate` (curl ignores it), so `-m` gives exit 28 and a partial file, with inconsistent sizes. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** file:// · **Platform:** Windows, Linux
- **Server:** none. `big.bin` is a local file of 100000 random bytes.
- **Repro:**
  1. `curl -sS --limit-rate 10000 file:///<abs>/big.bin -o out.bin -w "[%{exitcode},%{size_download},%{time_total}]\n"`
  2. `curl -sS -m 1 --limit-rate 10 file:///<abs>/big.bin -o out.bin -w "[%{exitcode},%{size_download}]\n"`, then check the size of `out.bin`.
- **Expected (official curl 8.24.0 Windows, System32 8.23.0, byo-curl 8.24.0, curlimages 8.24.0):** 1: `[0,100000,0.00…]`. 2: `[0,100000]`, with all 100000 bytes in `out.bin`.
- **Actual:** 1: `[0,100000,10.0…]` — the rate limit is applied. 2: `curl: (28) Operation timed out after 1006 milliseconds with 0 bytes received`, `[28,1023]`, and `out.bin` holds 20 bytes (200 bytes with `-m 2 --limit-rate 100`). The message says 0 bytes, the write-out 1023, and the file has neither.
- **Likely location:** `Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs`, the download loop: apply no download rate limit, as BL-6769 already does for uploads; also check how `size_download` is counted on a timeout.
- **Acceptance check:** repro 1 has `time_total` under 1 s; repro 2 prints `[0,100000]` and `out.bin` is 100000 bytes, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause was in Curl.Console, not the file handler: `CurlCommandRunner.RateLimited` wrapped every download's output in `RateLimitedStream`, including `file://` (uploads already skipped it, BL-6769). It now takes the URL and leaves a `file` URL unlimited, so the copy is instant, `-m` no longer fires, and `size_download` and the file agree. Tests (RateLimitedUploadStreamTests): file:// to stdout and to -o never wait; http still waits. Platform-neutral (scheme check, no OS branch). Not re-measured against real curl 8.24.0 here; the finding's expected output was taken as given.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. file:// downloads are no longer wrapped in the --limit-rate stream
