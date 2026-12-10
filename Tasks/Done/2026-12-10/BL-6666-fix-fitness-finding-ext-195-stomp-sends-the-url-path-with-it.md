---
id: BL-6666
title: Fix fitness finding EXT-195: stomp sends the URL path with its leading slash as the destination, so a plain-named destination cannot be reached and the message goes elsewhere with exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs, Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitTests/FitnessExt195Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6666 â€” Fix fitness finding EXT-195: stomp sends the URL path with its leading slash as the destination, so a plain-named destination cannot be reached and the message goes elsewhere with exit 0

## Goal

EXT-195 from the outside fitness review of 2026-12-10T1200 no longer reproduces: stomp sends the URL path with its leading slash as the destination, so a plain-named destination cannot be reached and the message goes elsewhere with exit 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-195`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 forms, Linux 1) · **Area:** `stomp`, `stomps` · **Platforms:** Windows, Linux
- **Impact:** silent wrong operation (exit 0; the message lands on an address nobody consumes).
- **Setup:** `apache/activemq-artemis:2.44.0-alpine` with `ARTEMIS_USER=au`, `ARTEMIS_PASSWORD=apw`, `ANONYMOUS_LOGIN=false`, STOMP 61613 published on `127.0.0.1:28562`; `artemis queue create --user au --password apw --name sq --address sq --anycast --durable --silent`.
- **Repro:** `curl -sS -u au:apw stomp://127.0.0.1:28562/sq -d s1 -w "[%{exitcode}]\n"`; also paths `//sq` and `/%2Fsq`; then `artemis address show` and `artemis queue stat`.
- **Expected:** `--extended-help` says stomp "SENDs the data to the URL path's destination". The port's amqp1 takes the path without its leading slash (`amqp1://127.0.0.1:28561/q1` reaches `q1`). STOMP destinations are opaque, and Artemis (like many brokers) names them without a slash. Drop the slash as amqp1 does, or document a URL form for a destination without one.
- **Actual:** every form exits 0; queue `sq` stays at 0; Artemis auto-creates addresses `/sq` and `//sq` holding the messages. No URL form reaches `sq`.
- **Likely location:** `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitLibrary/Client/StompClientFlow.cs` (destination from the URL path); ADR-1059.
- **Acceptance check:** a documented URL form puts a message on Artemis queue `sq` (`queue stat` shows 1), and `stomp://…/queue/sq` still reaches RabbitMQ's `/queue/sq`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] a documented URL form puts a message on Artemis queue `sq` (`queue stat` shows 1), and `stomp://…/queue/sq` still reaches RabbitMQ's `/queue/sq`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Stomp/Curl.Extended.Protocol.Stomp.UnitTests/FitnessExt195Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the destination was the whole URL path, so /sq was sent as '/sq'. Fix: StompProtocolHandler.DestinationPath (ADR-1593): one-segment path -> slashless name; '//x' -> '/x'; other paths unchanged (/queue/sq still reaches RabbitMQ). --extended-help text updated. Test: FitnessExt195Tests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: b6d59819 b9359254 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. stomp one-segment path names slashless destination (ADR-1593)
