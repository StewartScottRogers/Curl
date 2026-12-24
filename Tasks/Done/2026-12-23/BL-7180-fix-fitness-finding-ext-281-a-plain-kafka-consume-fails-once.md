---
id: BL-7180
title: Fix fitness finding EXT-281: A plain Kafka consume fails once the topic's oldest records have been deleted
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitTests/Client/KafkaEarliestOffsetTests.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitTests/Client/KafkaProtocolHandlerTests.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitTests/Client/KafkaAddressTests.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitTests/Wire/KafkaTestBytes.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7180 — Fix fitness finding EXT-281: A plain Kafka consume fails once the topic's oldest records have been deleted

## Goal

Finding EXT-281 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-281 [Medium] (new): A plain Kafka consume fails once the topic's oldest records have been deleted

- **Severity / confidence:** Medium, Confirmed on both platforms. The behaviour follows a documented default, so this is a design gap.
- **Area / platforms:** kafka. Windows and Linux.
- **Set-up:** `apache/kafka:4.4.0`. Publish `r1`, `r2`, `r3` to topic `rl`, then run `kafka-delete-records.sh` to offset 2. Normal retention also moves the log start.
- **Repro:** `curl -q -sS -m 10 kafka://127.0.0.1:P/rl`
- **Expected:** the records still in the topic (`r3`), or a documented way to ask for the earliest offset.
- **Actual:** `curl: (8) Kafka broker answered error 1 (OFFSET_OUT_OF_RANGE) for topic rl partition 0`, nothing written. `?offset=2` works, but the user cannot learn that number from the port. ADR-1076 sets the default to 0.
- **Likely source:** `KafkaAddress.OffsetOf` (returns 0, accepts digits only) and `KafkaClientFlow.ConsumeAsync`.
- **Acceptance check:** the repro prints `r3` and exits 0, or a documented `offset=earliest` does.

## Acceptance criteria

- [x] EXT-281's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes



Commit "fix(kafka): BL-7180 ..." (a9433588ad), ADR-1885. Cause: ADR-1076 started a consume with no `?offset=` at 0, which
no longer exists once records are deleted. It now asks ListOffsets v1 for the earliest offset when that first Fetch is
out of range.

Checked 2026-12-23 against a local `apache/kafka:4.4.0` container, records deleted to offset 2: the built curl prints
`r3` and exits 0 on Windows (`dotnet run`) and on Linux (self-contained non-AOT linux-x64 publish in a container);
`?offset=0` still exits 8 (Windows). The solution-wide build and test box is left for CI.

Seen to fail (session lane 4, 2026-12-23): with the old default offset and no ListOffsets retry, the three null-offset address rows and three consume tests fail; the named-offset test, a guard, fails when its guard is removed. The ListOffsets encoding test covers new code and cannot run without it.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 08388cbc be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
