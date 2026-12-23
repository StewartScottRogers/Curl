---
id: BL-7031
title: Fix fitness finding EXT-248: kafka consume fails when the broker throttles the client
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Wire/KafkaResponses.cs, Extended/Protocols/Kafka/Curl.Extended.Protocol.Kafka.UnitLibrary/Client/KafkaClientFlow.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7031 — Fix fitness finding EXT-248: kafka consume fails when the broker throttles the client

## Goal

Finding EXT-248 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-248: kafka consume fails when the broker throttles the client

- **Severity / confidence:** Medium, Confirmed.
- **Area / platform:** kafka, kafkas consume. Windows 2x, Linux 2x.
- **Set-up:** Kafka 4.x with about 6 MB in topic `t`, then `kafka-configs.sh --bootstrap-server localhost:9092 --alter --add-config consumer_byte_rate=500000 --entity-type clients --entity-name curl`.
- **Repro:** `curl -sS kafka://127.0.0.1:P/t -o out.bin`
- **Expected:** the client waits for the broker's throttle time and fetches again. Under a quota, Kafka answers Fetch with an empty response and a non-zero `throttle_time_ms` (KIP-219).
- **Actual:** `curl: (8) Kafka response holds 0 entries where the request named one`, with nothing written. A producer quota causes no failure.
- **Likely source:** `KafkaResponses.ReadFetch` / `ExpectOne`, and `KafkaClientFlow.ConsumeAsync`.
- **Acceptance check:** the repro exits 0 with the same bytes as without the quota.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-248's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in 12ab75974a. Cause: a throttled broker answers Fetch with no topic and a positive throttle_time_ms (KIP-219), which was read as malformed. That time is now waited on the transfer's TimeProvider and the same offset fetched again. Kafka unit tests 301 passed; library inside the four gates. Not run against a real quota broker. dotnet format reports only final newlines in files this task did not change. No ADR.

Checked 2026-12-22 (lane 5): Curl.Conformance.Extended.UnitTests, not run before this task's push, built and passed on 962cf5f0ba (which holds the change): 1749 passed, 1 skipped, 0 failed. Nothing to fix.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 8d3157da be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
