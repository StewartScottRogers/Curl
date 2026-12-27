---
id: BL-7351
title: Send an MCP stdio server's standard error where --stderr points
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/McpClient, Hosts/Curl/Curl.Console, Protocols/Abstractions, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7351 — Send an MCP stdio server's standard error where --stderr points

## Goal

With `--stderr`, what an MCP stdio server writes to its standard error goes where `--stderr` points.

## Context

Found checking BL-7340. `McpServerProcessStarter` starts the server with `RedirectStandardError = false`, so it inherits the process's real standard error. Read from the code, not measured.

## Acceptance criteria

- [x] A unit test shows the server's standard error bytes in the `--stderr` file, and on the process's standard error without the option.

## Notes

- While `--stderr` redirects, the server is started with standard error piped and Curl copies it there; without the option
  it is inherited as before (ADR-1936). `touches` was widened to the contracts and the composition that pass the stream.
- `McpStdioStandardErrorRedirectTests` with `RedirectedStandardError` made to give nothing: the file and the `--stderr -`
  cases failed, the no-option case passed (it pins what did not change).
- A first version guarded the already gated standard error a second time and hung every `--stderr` run; those tests hung on
  it, so it never reached a commit.
- Run of the built Curl against a server written for this, on Windows and on Linux (WSL): without the option the server's
  lines are on the process's standard error; with `--stderr <file>` they are in the file; with `--stderr -` they are on
  standard output; exit 0 and the tool list each time. `mcp+stdio://` is not a curl scheme, so there is no curl to compare.
- Not covered: a `curl-proto-<scheme>` helper still leaves its standard error on the process's (filed).
- One full check after the rebase: `Curl.Extended.Protocol.McpClient.IntegrationTests` passed its 4 tests and failed in
  `McpServerProcessStarterIntegrationTests ClassCleanup`: `System.UnauthorizedAccessException: Access to the path
  'echo-mcp-server.dll' is denied` at `EchoMcpServer.Dispose()`. The same project passed before the rebase. Filed.
## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: e04b1514.
- 2026-12-24: Doing -> Done. CI run 51731216700 passed
