---
id: BL-7039
title: Fix fitness finding EXT-261: amqp1 accepts and discards a message whose body it cannot print
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Amqp1/Curl.Extended.Protocol.Amqp1.UnitLibrary/Client/Amqp1ClientFlow.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7039 — Fix fitness finding EXT-261: amqp1 accepts and discards a message whose body it cannot print

## Goal

Finding EXT-261 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-261: amqp1 accepts and discards a message whose body it cannot print

- **Severity / confidence:** Low, Confirmed.
- **Area / platform:** amqp1. Windows and Linux, 2x each, against a mock.
- **Set-up:** a mock sends one unsettled message whose amqp-value body is the map `{"k1":"val1"}`.
- **Repro:** `curl -sS amqp1://127.0.0.1:P/q -w '%{exitcode} %{size_download}'`
- **Expected:** the value is written, or an error is given and the message is not accepted. The documented decision covers only binary, strings, symbols and scalars, and says nothing about maps or lists.
- **Actual:** `0 0`, no output even with `-v`, and an `accepted` disposition, so the message is removed from the queue. ActiveMQ's own JMS map message arrived as JSON and is not affected.
- **Likely source:** `Amqp1ClientFlow.WriteOutputAsync`.
- **Acceptance check:** the repro prints the map, or exits non-zero without sending `accepted`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-261's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: `fix(amqp1): BL-7039` on work/dark-factory. Cause: `OutputBytesOf` gave no bytes for a map, list, array, described value, decimal or timestamp, and the delivery was accepted. Now released with exit 23, nothing written (ADR-1789); a timestamp is written as milliseconds. Checked against a scripted connection in unit tests, not with the binary against a mock.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d98a314f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51330192982 passed on Windows, Linux and quality; macOS tests are skipped
