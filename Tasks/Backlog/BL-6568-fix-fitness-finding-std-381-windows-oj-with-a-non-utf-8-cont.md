---
id: BL-6568
title: Fix fitness finding STD-381: Windows -OJ with a non-UTF-8 Content-Disposition filename writes a file named with a lone surrogate; curl exits 23
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/ContentDispositionFileName.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd381Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6568 — Fix fitness finding STD-381: Windows -OJ with a non-UTF-8 Content-Disposition filename writes a file named with a lone surrogate; curl exits 23

## Goal

STD-381 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Windows -OJ with a non-UTF-8 Content-Disposition filename writes a file named with a lone surrogate; curl exits 23. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-381`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `-J` output naming, Windows build (Linux matches curl)
- **Mock:** answers with `Content-Disposition: attachment; filename="caf\xe9-17.txt"` (raw byte E9) and a 4-byte body.
- **Repro:** in an empty folder, `curl -sS -m 5 -OJ -w "%{filename_effective}|%{exitcode}\n" http://127.0.0.1:P/d/17`
- **Expected (System32 curl 8.23.0):** `curl: (23) client returned ERROR on write of 57 bytes`, exit 23, no file.
- **Actual (.NET):** exit 0, and a file named `caf\uDCE9-17.txt` (UTF-16 code units `99,97,102,56553,…`, a lone surrogate) holding `body`. 29 other odd `Content-Disposition` values (traversal, backslashes, reserved names, `filename*`, 300 characters, duplicates, empty, tab, DEL) match curl exactly.
- **Likely location:** the `-J` filename decoding in the CLI output layer (search for `filename_effective` / `ContentDisposition`).
- **Acceptance check:** the repro exits 23 and creates no file.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the repro exits 23 and creates no file.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/FitnessStd381Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
