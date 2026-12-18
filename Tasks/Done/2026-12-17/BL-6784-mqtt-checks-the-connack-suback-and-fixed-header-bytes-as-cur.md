---
id: BL-6784
title: MQTT checks the CONNACK, SUBACK and fixed-header bytes as curl 8.24.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttPacketReader.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttFixedHeader.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttSession.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6784 - MQTT checks the CONNACK, SUBACK and fixed-header bytes as curl 8.24.0 does

## Goal

A wrong CONNACK first byte or a zero-length packet where a body is needed ends the transfer with exit 8, and a SUBACK split over several reads is read whole.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes: `mqtt: verify CONNACK fixed header byte [439]`, `mqtt: reject unexpected zero-length packets [438]` and `mqtt: resume reading a fragmented SUBACK [351]`. Their upstream cases are the unit tests unit4998 and unit4999, which the harness has no port of, so the gap run cannot see them.

unit4999 expects CURLE_WEIRD_SERVER_REPLY (exit 8) and no output for a CONNACK of `21 02 00 00`, `30 02 00 00`, `ff 02 00 00` (only `20 02 00 00` is valid), for the zero-length `20 00` in place of a CONNACK, `30 00` as a PUBLISH, `90 00` as a SUBACK and `00 00`; it accepts `d0 00` (PINGRESP) and `e0 00` (DISCONNECT) without changing the state. unit4998: a SUBACK `90 03 00` arriving before `01 00` is resumed and the PUBLISH after it is delivered.

Measured with this repository's build against a loopback server that answers CONNECT with `21 02 00 00`, `30 02 00 00` or `ff 02 00 00`: Curl accepts it and sends SUBSCRIBE; with `20 00` it stalls until the server closes. (The harness cases test2206 and test2207 on zero-length packets already pass.)

## Acceptance criteria

- [x] A loopback MQTT server answering CONNECT with `21 02 00 00`, `30 02 00 00`, `ff 02 00 00` or `20 00` makes `curl mqtt://HOST:PORT/topic` exit 8 before any SUBSCRIBE is sent; `20 02 00 00` still works.
- [x] A SUBACK delivered in two reads (`90 03 00`, then `01 00`) is accepted and the following PUBLISH body is written; a zero-length SUBACK `90 00` or PUBLISH `30 00` exits 8; PINGRESP and DISCONNECT with length 0 are accepted.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Implemented as curl 8.24.0's mqtt_doing: CONNACK first byte must be exactly 0x20 (message 'Expected CONNACK (0x20) but got 0x..'), an empty packet other than DISCONNECT/PINGRESP is exit 8 ('Broker sent unexpected zero-length packet (header byte=0x..)'), and PINGRESP keeps the awaited state (so a PINGRESP before the CONNACK still awaits the CONNACK). The 8.21.0 pass-over states (LeavingBodyUnread, StateNotHandled) and their log lines were removed as unreachable. A fragmented SUBACK was already read whole by MqttPacketReader.ReadBodyAsync; a unit test pins it. No upstream harness case newly passes (unit4998/unit4999 have no port), so the ratchet list is unchanged. Quality gates: 0 failing members.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 940b2275 ca64cbb2 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. MQTT matches curl 8.24.0 CONNACK, zero-length and SUBACK handling
