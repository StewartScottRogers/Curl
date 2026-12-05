---
id: BL-6384
title: Fix fitness finding STD-286: Windows: non-ASCII command-line arguments are converted to the ANSI code page, so they become `?` (URLs, headers, bodies and file names corrupted), and `-V` lacks `Unicode`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/AnsiCodePageArguments.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs, Hosts/Curl/Curl.Console.UnitTests/UnicodeArgumentsTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-04
---
# BL-6384 — Fix fitness finding STD-286: Windows: non-ASCII command-line arguments are converted to the ANSI code page, so they become `?` (URLs, headers, bodies and file names corrupted), and `-V` lacks `Unicode`

## Goal

STD-286 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows: non-ASCII command-line arguments are converted to the ANSI code page, so they become `?` (URLs, headers, bodies and file names corrupted), and `-V` lacks `Unicode`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-286`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (silent data corruption and wrong file names) · **Confidence:** Probable as a defect (the behaviour is Confirmed, 2 runs; it depends on which curl 8.23.0 Windows build is the reference) · **Area:** Windows argument decoding, `-V`
- **Repro (echo server on 127.0.0.1:P):**
  ```
  curl -s -d "v=日本" -H "X-J: 日本" "http://127.0.0.1:P/echo?q=日本"
  curl -sS -o "日本.txt" http://127.0.0.1:P/anything/x
  curl -sS --create-dirs -o "日本/語/f.txt" http://127.0.0.1:P/anything/x
  curl -V
  ```
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0, a Unicode build):** query, header and body sent as UTF-8 (`e6 97 a5 e6 9c ac`); files `日本.txt` and `日本\語\f.txt`; `-V` Features: `alt-svc AsynchDNS HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz SPNEGO SSL SSPI threadsafe Unicode UnixSockets`.
- **Actual (.NET Windows):** sent as `??` (and `é` as Latin-1 byte 0xE9); files `__.txt` and `__\_\f.txt`; `--output-dir "od/日本"` fails with `Error creating directory od/??`, exit 23; `-V` has no `Unicode`. The Linux build sends UTF-8 correctly.
- **Caveat:** this is deliberate in the port (ADR-0838; ADR-0021 leaves `Unicode` out of `-V` because the measured mingw build did not print it) and matches Git for Windows curl 8.22.0, which is not a Unicode build. ADR-1528 names Git for Windows' curl 8.23.0 as the gap reference. If that build is also non-Unicode, record the choice explicitly; if it is Unicode (as Windows' own 8.23.0 is), this is a defect.
- **Likely location:** `Hosts/Curl/Curl.Console/AnsiCodePageArguments.cs` (use the UTF-16 arguments converted to UTF-8); `CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs`, `WindowsFeaturesLine`.
- **Acceptance check:** the echo shows UTF-8 bytes `e6 97 a5 e6 9c ac`, `日本.txt` is created, and `curl -V` lists `Unicode` between `threadsafe` and `UnixSockets` — or an ADR records that the reference Git for Windows 8.23.0 build is non-Unicode and does the same.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the echo shows UTF-8 bytes `e6 97 a5 e6 9c ac`, `日本.txt` is created, and `curl -V` lists `Unicode` between `threadsafe` and `UnixSockets` — or an ADR records that the reference Git for Windows 8.23.0 build is non-Unicode and does the same. Either a fix or an ADR recording the difference ("Decided by Claude under Stewart's delegation") satisfies this finding, as its acceptance check says.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Hosts/Curl/Curl.Console.UnitTests/UnicodeArgumentsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-04: Backlog -> Doing. Criteria at claim: 79d64529 965f71bb 06ae493a efc6e1b7.
- 2026-12-04: Done. Matched System32 curl 8.23.0 (a Unicode build), ADR-1542 supersedes ADR-0838 and in part ADR-0741, ADR-0830, ADR-0840, ADR-0846, ADR-1360 and ADR-0021. Repro on Windows: System32 curl and Curl both send `POST /echo?q=` e6 97 a5 e6 9c ac with the same header and body bytes, both create `日本.txt` and `日本\語\f.txt`, and both `-V` Features lines list `threadsafe Unicode UnixSockets`. Follow-ups: BL-6416 (protocol libraries' ANSI text), BL-6417 (--create-dirs on a malformed URL).
- 2026-12-04: Doing -> Done. Matched System32 curl 8.23.0 (Unicode build); ADR-1542
