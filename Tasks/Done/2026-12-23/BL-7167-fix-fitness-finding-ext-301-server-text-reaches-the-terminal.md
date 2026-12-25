---
id: BL-7167
title: Fix fitness finding EXT-301: Server text reaches the terminal with raw control characters
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/GraphQl/Curl.Extension.GraphQl.UnitLibrary/GraphQlErrorListing.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7167 — Fix fitness finding EXT-301: Server text reaches the terminal with raw control characters

## Goal

Finding EXT-301 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states. High whatever its severity, because the review lists it as a security blocker.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-301 [Low] (new): Server text reaches the terminal with raw control characters

- **Severity / confidence:** Low, Confirmed on Windows (hex dump for the first two).
- **Repro:** an error message holding `\u001b[31m` from a `--connect-rpc stream` end-of-stream error, a `--graphql` error, or an `mcp+stdio` JSON-RPC error.
- **Expected:** escaped or removed, as EXT-114 asked for NATS and AMQP.
- **Actual:** the ESC byte is written to stderr. In mcp tool lists, a tool name containing a newline makes an extra line that looks like another tool, and ESC in a description is written to stdout.
- **Acceptance:** no bytes below 0x20 from the server appear inside these messages or list fields.

## Acceptance criteria

- [x] EXT-301's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit fb2dd6a660. Server text in the `--graphql` error lines, the `--connect-rpc stream` error and MCP messages and tool lines has its control characters escaped as `\xHH` (`ServerTextEscaping`). Checked end to end for connect, graphql and mcp+stdio. Other extensions' messages are BL-7228 (read only).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cf1e8739 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51426569634 passed
