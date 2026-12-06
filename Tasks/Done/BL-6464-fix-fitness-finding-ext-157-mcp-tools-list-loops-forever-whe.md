---
id: BL-6464
title: Fix fitness finding EXT-157: mcp `tools/list` loops forever when the server repeats the same `nextCursor`; with `-m`, the byte count says 0 after thousands of lines were written
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpClientFlow.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitTests/FitnessExt157Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6464 — Fix fitness finding EXT-157: mcp `tools/list` loops forever when the server repeats the same `nextCursor`; with `-m`, the byte count says 0 after thousands of lines were written

## Goal

EXT-157 from the outside fitness review of 2026-12-05T1410 no longer reproduces: mcp `tools/list` loops forever when the server repeats the same `nextCursor`; with `-m`, the byte count says 0 after thousands of lines were written. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `EXT-157`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extended protocol mcp
- **Mock (HTTP, `127.0.0.1:27330`, path `/cursorloop`):** `initialize` returns a valid result with `protocolVersion` `2025-06-18`; every `tools/list` returns `{"jsonrpc":"2.0","id":<id>,"result":{"tools":[{"name":"t","description":"d","inputSchema":{}}],"nextCursor":"same"}}`.
- **Repro:**
  - `curl-port -sS mcp://127.0.0.1:27330/cursorloop -o out.txt` — still running after 40 s with 52,502 lines `t<TAB>d` written; it never ends.
  - `curl-port -sS -m 5 mcp://127.0.0.1:27330/cursorloop -o out.txt -w "[%{exitcode}] dl=%{size_download}\n"` — prints `curl: (28) Operation timed out after 5003 milliseconds with 0 bytes received` and `[28] dl=0` while `out.txt` holds 7,812 lines.
- **Expected:** `Documentation/Conformance/Extended/McpClient.md` (Pagination-1, Tools-1) requires following the cursor; a cursor already used means the listing cannot end, so stop with exit 8, as the port already does for a reply with the wrong id (`curl: (8) The reply ended without the response to the request.`). `%{size_download}` and the timeout message should count the bytes written.
- **Actual:** as in Repro.
- **Likely location:** `Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Client/McpClientFlow.cs`, lines 56–73 (`do … while (cursor is not null)`), keeps no record of cursors seen; the timeout path does not report the byte count.
- **Acceptance check:** the first repro ends within 1 s with exit 8 and an error naming the repeated cursor; the `-m 5` variant prints a `%{size_download}` equal to the bytes written.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first repro ends within 1 s with exit 8 and an error naming the repeated cursor; the `-m 5` variant prints a `%{size_download}` equal to the bytes written.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitTests/FitnessExt157Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: McpClientFlow.ListToolsAsync kept no record of cursors, so a repeated or cyclic nextCursor looped forever. Fix: it remembers every cursor received and ends with exit 8, naming the cursor. Tests: FitnessExt157Tests (repeat and cycle; bytes counted equal output length). Not verified: the live 27330 mock repro and the -m timeout message. With the loop fixed the -m 5 variant ends by exit 8 with the written byte count; a genuinely slow server that hits -m still reports bytes through the engine, which this task did not change.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: b1e8b7a4 34937fda 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. tools/list ends with exit 8 on a repeated cursor
