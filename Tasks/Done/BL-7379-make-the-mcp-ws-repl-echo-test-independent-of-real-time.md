---
id: BL-7379
title: Make the MCP --ws-repl echo test independent of real time
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Mcp/Curl.Mcp.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7379 — Make the MCP --ws-repl echo test independent of real time

## Goal

The two `--ws-repl` tests of the MCP `curl` tool cannot end with a timeout because the computer is busy.

## Context

CI run 51731216700 (8b89e9a908), job "Build and test (windows-latest)": `RunAsync_WsReplWithStdin_SendsEachLineAndPrintsTheEchoesAndExitsZero` [7 s], expected exit 0, actual 28, `curl: (28) Connection timed out after 6429 milliseconds`. The command line had a real `-m 5` against an in-memory server. The quality shards of the same run passed.

## Acceptance criteria

- [x] The command line of `McpCurlToolWebSocketReplTests` carries no real time limit, and `Curl.Mcp.UnitTests` passes.

## Notes
- **Closing, 2026-12-25.** The criterion was written after the task was claimed. The coordinator checked it against the request made to session lane 2 and claimed the task again with it unchanged. CI run 51748380252 on `58a95bb974`, which holds the change, passed.

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: fbecace0.

Session lane 2, 2026-12-25.
- BL-7351 ruled out as a slowdown: the failing test run alone 20 times at each commit, turn about, on this computer. 99a4f7f455: 20 passed, min 518 ms, median 608 ms. 8b89e9a908: 20 passed, min 528 ms, median 638 ms. The slowest run of each printed as 1 s.
- Fix: `-m 5` removed; the limit is not what either test is about. Curl.Mcp.UnitTests 717 passed.
- 2026-12-25: Doing -> Backlog. claimed before its criteria were written; claiming it again with them
- 2026-12-25: Backlog -> Doing. Criteria at claim: cf241333.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
