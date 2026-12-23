---
id: BL-7030
title: Fix fitness finding EXT-247: mcp: a result with an event-stream line over 65,536 bytes is lost with exit 8, after the tool ran
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/StreamableHttp/McpHttpConnectionReader.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/StreamableHttp/McpEventStreamReader.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7030 — Fix fitness finding EXT-247: mcp: a result with an event-stream line over 65,536 bytes is lost with exit 8, after the tool ran

## Goal

Finding EXT-247 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-247: mcp: a result with an event-stream line over 65,536 bytes is lost with exit 8, after the tool ran

- **Severity / confidence:** Medium, Confirmed.
- **Area / platform:** mcp, mcps. Windows and Linux.
- **Set-up:** the MCP reference server ("everything", streamable HTTP) on P.
- **Repro:** build `body.json` as `{"name":"echo","arguments":{"message":"<66000 x characters>"}}`, then `curl -sS mcp://127.0.0.1:P/mcp -d @body.json`
- **Expected:** the tool's text on stdout, exit 0. The help states no limit, and tool results of this size (file contents, images) are normal.
- **Actual:** `curl: (8) An event stream line is longer than 65536 bytes.` 60,000 characters work; 66,000 and 200,000 fail. The tool has already run, so any side effect has happened and its result cannot be recovered.
- **Likely source:** `McpHttpConnectionReader.cs`, `MaxLineLength = 65536`, used by `McpEventStreamReader.TakeUntilLineEnd`.
- **Acceptance check:** messages of 66,000 and 1,000,000 characters are printed whole with exit 0.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-247's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in 017a496e6c. Cause: McpEventStreamReader held each event-stream line to the response head's 65,536 bytes; the limit is gone there, as an application/json reply and stdio already had none. Response head and chunk-size lines keep it. McpClient unit tests 260 passed, Curl.Conformance.Extended.UnitTests 1749 passed 1 skipped; library inside the four gates. 66,000 and 1,000,000 characters are pinned by handler tests over a recorded connection, not run against the reference MCP server. No ADR.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 38adf5a3 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
