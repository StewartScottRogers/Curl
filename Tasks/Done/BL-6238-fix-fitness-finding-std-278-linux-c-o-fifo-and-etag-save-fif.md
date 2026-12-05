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
completed: 2026-12-03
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

- [x] the `-C -` repro gives rc=0 with 100 bytes received; the `--etag-save` repro ends within 2 seconds.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Console.UnitTests/NamedPipeResumeAndEtagSaveTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-03 in WSL with curl 8.18.0 (OpenSSL), a loopback `nc` responder and `mkfifo` + `cat p > got.txt`:
- `curl -C - -o p` rc=0, 100 bytes received (stat sizes a FIFO 0; no open for reading).
- `curl --etag-save p -o /dev/null` rc=23 `client returned ERROR on write of 16 bytes` (16 = the `ETag: "abc123"\r\n` header line); `--etag-save /dev/null` also rc=23, a regular file rc=0.
Curl before: both rc=124. Cause: `ResolveResumeFromAsync` opened the FIFO for reading (blocks for a writer, which is the transfer itself); `--etag-save` closed the setup open, so `cat` saw EOF, and the per-ETag truncating open blocked with no reader.
Fix: `IOutputPaths.IsSpecialFile` (exists, not a regular file, not a directory; false on Windows) over the existing `NativeRegularFileTest`. `-C -` on such a path resolves to 0 without opening it. `SaveEtagToFileAsync` throws on such a path, `EtagSaveStream` reports the header line length, and `PerformThroughEasyAsync` turns the result into curl's `client returned ERROR on write of N bytes`.
After (Curl linux-x64 self-contained, in WSL): `-C -` rc=0 got=100; `--etag-save p` rc=23 with curl's message in under 1 s; `/dev/null` rc=23; regular file rc=0 and `"abc123"` saved.
Tests: Curl.Console.UnitTests/NamedPipeResumeAndEtagSaveTests.cs, 9 tests (8 run on Windows, 1 real-mkfifo test is OSCondition non-Windows; the rest use InMemoryFileSystem). Console fast tests 3638 passed, 42 skipped; Core 2083 passed.
Quality (Measure-CodeQuality.ps1 -Library Curl.Console -SkipTestRun over Console.UnitTests coverage): every changed member passes; the 10 members still failing are pre-existing and untouched (DebugWriteOutStandIn, OpenDiagnosticLogAsync, FormFileParts lambda, HonouredHstsClockOf, DataFileReader lambda).

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: d65e8506 3a2d1081 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. FIFO -C - and --etag-save fixed to match curl; tests and quality pass
