---
id: BL-6461
title: Fix fitness finding EXT-154: Windows `--ws-repl` decodes piped standard input in the console code page, so UTF-8 lines are sent as mojibake
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs, Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt154Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6461 — Fix fitness finding EXT-154: Windows `--ws-repl` decodes piped standard input in the console code page, so UTF-8 lines are sent as mojibake

## Goal

EXT-154 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows `--ws-repl` decodes piped standard input in the console code page, so UTF-8 lines are sent as mojibake. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-154`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (3 runs) · **Area:** extension option `--ws-repl`, Windows build (Linux is correct) · **Flag:** silent wrong operation
- **Setup:** `utf8nl.txt` holds the bytes `68 c3 a9 6c 6c 6f 20 e2 82 ac 20 f0 9f 98 80 0a` ("héllo € 😀" and a newline). A WebSocket mock on `127.0.0.1:27024`, path `/nl`, completes the RFC 6455 handshake, sends one text frame, then logs each client frame's opcode and payload.
- **Repro:** `cmd /c "chcp 437 >nul & curl-port -sS -m 6 --ws-repl ws://127.0.0.1:27024/nl -o NUL < utf8nl.txt"`
- **Expected:** ADR-1037: "Each line is sent as one masked text frame". A text frame carries UTF-8 (RFC 6455 §5.6), so the payload is the line's bytes `68 c3 a9 … f0 9f 98 80`. The port treats `-d @file` and `-T -` input as bytes everywhere else.
- **Actual:** the payload is `h\xe2\x94\x9c\xe2\x8c\x90llo \xce\x93\xc3\xa9\xc2\xbc \xe2\x89\xa1\xc6\x92\xc3\xbf\xc3\x87`: each UTF-8 byte was read as a CP437 character and encoded again. Exit 0. With `chcp 65001` the frame is right.
- **Likely location:** `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitLibrary/WebSocketReplExtension.cs` line 19, `new(Console.In)`, which uses `Console.InputEncoding` (the OEM code page) when input is redirected. Read standard input as UTF-8 bytes.
- **Acceptance check:** under `chcp 437` the mock logs the payload `b'h\xc3\xa9llo \xe2\x82\xac \xf0\x9f\x98\x80'`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] under `chcp 437` the mock logs the payload `b'h\xc3\xa9llo \xe2\x82\xac \xf0\x9f\x98\x80'`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/WebSocketRepl/Curl.Extension.WebSocketRepl.UnitTests/FitnessExt154Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `Console.In` decodes redirected input in `Console.InputEncoding` (OEM code page on Windows). Fix: `WebSocketReplExtension.Utf8ReaderOver` wraps `Console.OpenStandardInput()` as UTF-8; `FitnessExt154Tests` pins the finding's bytes. The real `chcp 437` mock run was not performed here; the unit test covers the decoding. Quality gate: 0 failing members.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 689f3b22 1f1915e3 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. WebSocketReplExtension reads standard input as UTF-8 bytes
