---
id: BL-6238
title: Fix fitness finding STD-278: Linux: -C - -o <FIFO> and --etag-save <FIFO> hang
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console/DeferredOutputFileStream.cs, Curl.Console/CurlCommandRunner.EtagFiles.cs, Curl.Core.UnitLibrary/FileSystem/EndAppendingStream.cs, Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs, Curl.Console.UnitTests/NamedPipeResumeAndEtagSaveTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6238 — Fix fitness finding STD-278: Linux: -C - -o <FIFO> and --etag-save <FIFO> hang

## Goal

STD-278 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Linux: -C - -o <FIFO> and --etag-save <FIFO> hang. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (rare) · **Confidence:** Confirmed (2 runs) · **Area:** named-pipe output, Linux build. Next to the recent named-pipe and append fixes.
- **Server:** any HTTP server on `127.0.0.1:P` serving a 100-byte file and a URL that sends an `ETag`.
- **Repro (bash):**
  - `mkfifo p; (cat p > got.txt) & timeout 10 curl -sS -C - -o p http://127.0.0.1:P/<100-byte file>; echo rc=$?; wc -c < got.txt`
  - the same FIFO setup with `timeout 10 curl -sS --etag-save p -o /dev/null http://127.0.0.1:P/<URL with ETag>; echo rc=$?`
- **Expected (REF2 8.18):** `-C -`: rc=0 and `got.txt` holds 100 bytes. `--etag-save`: `curl: (23) client returned ERROR on write of 16 bytes`, rc=23. (`-C 10 -o p` works in both.)
- **Actual (.NET Linux):** rc=124 (killed by `timeout`) in both cases; `got.txt` is empty.
- **Likely location:** `-C -`: the append open (`EndAppendingStream` / `PhysicalFileSystem` `FileWriteMode.Append`, ADR-1520) or the resume-size probe in `Curl.Console/DeferredOutputFileStream.cs` blocks on a FIFO. `--etag-save`: `Curl.Console/CurlCommandRunner.EtagFiles.cs`.
- **Acceptance check:** the `-C -` repro gives rc=0 with 100 bytes received; the `--etag-save` repro ends within 2 seconds.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the `-C -` repro gives rc=0 with 100 bytes received; the `--etag-save` repro ends within 2 seconds.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/NamedPipeResumeAndEtagSaveTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: d65e8506 3a2d1081 06ae493a efc6e1b7.
