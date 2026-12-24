---
id: BL-7207
title: Fix fitness findings EXT-298, EXT-299: an mcp server's ping left unanswered, and structuredContent not printed
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Stdio/McpStdioSession.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/StreamableHttp/McpStreamableHttpTransport.cs, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary/Wire/McpCallToolResult.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7207 — Fix fitness findings EXT-298, EXT-299: an mcp server's ping left unanswered, and structuredContent not printed

## Goal

Findings EXT-298, EXT-299 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-298 [Low] (new): Mcp never answers a server's `ping`

- **Severity / confidence:** Low, Confirmed for mcp+stdio on Windows and Linux.
- **Repro:** a stdio server that sends `{"jsonrpc":"2.0","id":"s1","method":"ping"}` after `tools/list` and waits for the reply. `curl -sS -m 4 'mcp+stdio://localhost/python3?-I&server.py'`
- **Expected:** MCP 2025-06-18, Ping: the receiver must respond promptly with an empty response.
- **Actual:** no reply, exit 28. ADR-1031 records skipping server requests but not the ping rule.
- **Likely source:** `McpStdioSession.SendRequestAsync`. `McpStreamableHttpTransport` also skips server requests.
- **Acceptance:** the server receives `{"jsonrpc":"2.0","id":"s1","result":{}}` and the tools are listed.

### EXT-299 [Low] (new): Mcp prints nothing, with exit 0, for a tool result that has only `structuredContent`

- **Severity / confidence:** Low, Confirmed once on Windows, plus source.
- **Repro:** a tool answering `{"content":[],"structuredContent":{"v":1},"isError":false}`; call it with `-d '{"name":"t"}'`.
- **Expected:** the JSON, or a message. The server should also send text (MCP, Structured Content), but losing the result silently is wrong.
- **Actual:** empty output, exit 0.
- **Likely source:** `McpCallToolResult` has no such member.
- **Acceptance:** `{"v":1}` is printed.

## Acceptance criteria

- [ ] EXT-298's acceptance check holds on the platforms it names.
- [ ] EXT-299's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 38612748 f5fcde76 be179a8f 06ae493a c271975f efc6e1b7.
