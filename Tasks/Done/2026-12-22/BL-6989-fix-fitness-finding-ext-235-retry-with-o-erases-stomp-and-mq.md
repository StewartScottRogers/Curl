---
id: BL-6989
title: Fix fitness finding EXT-235: `--retry` with `-o` erases stomp and mqtt5 messages that were already received and acknowledged
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.Retry.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileTransfer.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6989 — Fix fitness finding EXT-235: `--retry` with `-o` erases stomp and mqtt5 messages that were already received and acknowledged

## Goal

Finding EXT-235 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-235: `--retry` with `-o` erases stomp and mqtt5 messages that were already received and acknowledged

- **Severity / confidence:** High (data loss), Confirmed.
- **Area / platform:** stomp and mqtt5 subscribe with `--retry`. Windows and Linux, 2x each.
- **Set-up:** RabbitMQ with STOMP on P and MQTT on P2.
- **Repro:**
  1. Publish `msg1 `, `msg2 ` and `msg3 ` with `curl -sS -u guest:guest stomp://127.0.0.1:P/queue/q -d "msg1 "` and so on.
  2. `curl -sS -m 3 --retry 1 --retry-delay 1 -u guest:guest stomp://127.0.0.1:P/queue/q -o out.txt`
  3. Read `out.txt`, then subscribe again.
  4. mqtt5: run `curl -sS -m 3 --retry 1 --retry-delay 1 -u guest:guest mqtt5://127.0.0.1:P2/t -o out.txt` and publish `mm` to `t` in the first second.
- **Expected:** acked messages stay in the output file. A subscription has no natural end on these brokers, so `-m` is the usual way to stop one. The retry should append or not happen once messages have been delivered.
- **Actual:** the first attempt reports `(28) Operation timed out after 3009 milliseconds with 15 bytes received`, the second `... with 0 bytes received`. `out.txt` is then empty and the stomp queue is empty: 3 of 3 messages lost. mqtt5 loses its one message the same way.
- **Likely source:** `Hosts/Curl/Curl.Console/CurlCommandRunner.Retry.cs` and `CurlCommandRunner.OutputFileTransfer.cs`. The output is emptied before the retry, although a repeat cannot fetch the same data. Not traced further.
- **Acceptance check:** after step 2, `out.txt` holds `msg1 msg2 msg3 `. The mqtt5 file holds `mm`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-235's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced in unit form first: three of the four new runner tests failed before the fix.
- Fix (ADR-1692): a handler declares unrepeatable bytes (`UnrepeatableOutput`), and `--retry` keeps them in the
  `-o` file. Declared by stomp, mqtt5 (not retained messages), amqp, amqp1 and nats subscriptions; not kafka or redis.
- RabbitMQ 4 in Docker, `-o` with `--retry 1`: Windows build and the same `curl.dll` on Linux (`dotnet/sdk:10.0`)
  both left `msg1 msg2 msg3 ` (stomp) and `mm` (mqtt5, `-m 6`/`-m 8`) in the file.
- Tests (fast): Abstractions 2033, Stomp 103, Mqtt5 255, Nats 117, Amqp0 152, Amqp1 248, Conformance.Extended 1740,
  Curl.Console 3842 passed, none failed. `dotnet format --verify-no-changes` clean on the changed files.
- Quality: scored (`-SkipTestRun`) from the coverage of the seven changed libraries' own test projects, not a full
  `-Library` run. The five protocol libraries are at 100/100 with no failing member. Curl.Console (10) and
  Protocol.Abstractions (8) list members this change does not touch, which other test projects cover; no member it
  touches fails. CI scores the whole.
## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: f2208033 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51099543565 (40e81d530a) passed build, fast tests and quality on Windows and the build and tests on Linux. GitHub had no macOS runner, so macOS is not yet run.
