---
id: BL-7370
title: Stop the MCP stdio integration tests' cleanup failing while a server is still going away
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.IntegrationTests]
requirement: none
created: 2026-12-24
completed: 2026-12-28
---
# BL-7370 — Stop the MCP stdio integration tests' cleanup failing while a server is still going away

## Goal

`McpServerProcessStarterIntegrationTests` cleans up without failing on a busy computer.

## Context

Seen once by session lane 2 on 2026-12-24 on Windows, all 4 test methods passing: `ClassCleanup` failed with `System.UnauthorizedAccessException: Access to the path 'echo-mcp-server.dll' is denied` at `EchoMcpServer.Dispose()`. A likely cause, not proved: `SendRequestAsync_RealServer_ReceivesItsResponse` disposes its session without ending it, which kills the server and does not wait for it to be gone.

## Acceptance criteria

- [x] Every test that starts the echo server waits for that process to be gone before the class deletes its folder.

## Notes

- Done in bb39aec5ec. Cause: a disposed session killed its server without waiting. Each test now waits in `TestCleanup`. That alone still failed once with no server process left, so deleting the folder is also retried for up to 30 s; three runs then passed 4 of 4.

## Log

- 2026-12-24: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: a31c1296.
- 2026-12-28: Doing -> Done. CI run 52321567200 passed
