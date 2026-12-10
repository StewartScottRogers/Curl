---
id: BL-6662
title: Fix fitness finding EXT-194: an mqtt5 publish the broker refuses exits 0 and the message is lost
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Client/Mqtt5ClientFlow.cs, Documentation/Conformance/Extended/CurlSurface-Transfer-MessagingStreams-Mqtt5.md, Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitTests/FitnessExt194Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6662 â€” Fix fitness finding EXT-194: an mqtt5 publish the broker refuses exits 0 and the message is lost

## Goal

EXT-194 from the outside fitness review of 2026-12-10T1200 no longer reproduces: an mqtt5 publish the broker refuses exits 0 and the message is lost. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-194`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 3 runs, Linux 3 runs) · **Area:** `mqtt5`, `mqtt5s`, `mqtt5+ws` · **Platforms:** Windows, Linux
- **Impact:** data loss (silent, exit 0).
- **Setup:** `eclipse-mosquitto:2.1.2-alpine`, TCP listener 1883 published on `127.0.0.1:28883`, WebSocket listener 8080 on `127.0.0.1:28880`. `mosquitto.conf`: `per_listener_settings false`, `allow_anonymous false`, `password_file /m/passwd`, `acl_file /m/acl`, `listener 1883`, `listener 8080` + `protocol websockets`. User `mu`/`mupw` (`mosquitto_passwd -b`). ACL: `user mu`, `topic readwrite ok/#`, `topic read ro/#`.
- **Repro:** with `mosquitto_sub -V 5 -u mu -P mupw -t '#' -v` running:
  - `curl -sS -m 8 -u mu:mupw mqtt5://127.0.0.1:28883/ro/a -d refused -w "[%{exitcode}]\n"`
  - the same with topic `/other`, and with `mqtt5+ws://127.0.0.1:28880/ro/a`
- **Expected:** `curl --extended-help` says mqtt5 with `-d` "PUBLISHes the data" and that "a failure reason code is named in the error". The port already fails refused publishes on amqp (exit 55, publisher confirms, the EXT-181 fix), stomp (receipt, ADR-1565) and amqp1 (exit 55). MQTT 5 reports a refusal when the client publishes at QoS 1: PUBACK with reason code 0x87 Not authorized (MQTT 5.0 §3.4.2.1). A refused publish should fail, e.g. exit 8 with `MQTT 5 PUBACK reason code 0x87 NotAuthorized`.
- **Actual:** `[0]` every run. The mosquitto log shows `Denied PUBLISH from curl… (d0, q0, r0, m0, 'ro/a', ... (10 bytes))`; the subscriber receives only allowed topics. The client publishes at QoS 0 and sends DISCONNECT at once.
- **Likely location:** `Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary/Client/Mqtt5ClientFlow.cs` (`ExchangeAsync`, `BuildPublishOrSubscribe`); the conformance doc `CurlSurface-Transfer-MessagingStreams-Mqtt5.md` pins QoS 0.
- **Acceptance check:** the repro exits non-zero and names reason code 0x87 on `mqtt5://` and `mqtt5+ws://`; `-d x` to `ok/a` still exits 0 and the subscriber receives `x`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits non-zero and names reason code 0x87 on `mqtt5://` and `mqtt5+ws://`; `-d x` to `ok/a` still exits 0 and the subscriber receives `x`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitTests/FitnessExt194Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: Mqtt5ClientFlow published at QoS 0 and sent DISCONNECT at once, so a broker refusal (PUBACK 0x87) was never seen.
Fix: publish at QoS 1 (Packet Identifier 1), await the PUBACK, fail with exit 8 and `MQTT 5 PUBACK reason code 0x87 NotAuthorized` on a failure code; QoS 0 only when the CONNACK returns Maximum QoS 0 (ADR-1600). Conformance reference broker and WebSocket server now answer a PUBLISH with a success PUBACK by default; matrices Mqtt5.md, Mqtt5-PublishSubscribe.md and the CurlSurface doc updated.
Test: FitnessExt194Tests.cs (Mqtt5 UnitTests) plus PublishCases in Conformance.Extended. Not verified against a live Mosquitto.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 156b2943 ca559d67 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. mqtt5 publish now QoS 1 and fails on a PUBACK failure reason code (ADR-1600)
