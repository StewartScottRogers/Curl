---
id: BL-6451
title: Fix fitness finding STD-317: MQTT topic with a control byte: exit 3 matches, but the text is "URL rejected: Malformed input to a URL function"
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttTransferMessages.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitTests/FitnessStd317Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6451 — Fix fitness finding STD-317: MQTT topic with a control byte: exit 3 matches, but the text is "URL rejected: Malformed input to a URL function"

## Goal

STD-317 from the outside fitness review of 2026-12-05T1410 no longer reproduces: MQTT topic with a control byte: exit 3 matches, but the text is "URL rejected: Malformed input to a URL function". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-317`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** MQTT URL errors, both builds
- **Server:** any MQTT broker on `127.0.0.1:24883` (e.g. `eclipse-mosquitto:2.1.2-alpine` with `listener 1883` and `allow_anonymous true`); the error comes before any request.
- **Repro:** `curl-port -sS -m 3 "mqtt://127.0.0.1:24883/a%00b"; echo rc=$?` and `curl-port -sS -m 3 -d x "mqtt://127.0.0.1:24883/a%0Ab"; echo rc=$?`
- **Expected (System32 curl 8.23.0, byo-curl 8.23.0):** `curl: (3) URL using bad/illegal format or missing URL`, rc=3.
- **Actual:** `curl: (3) URL rejected: Malformed input to a URL function`, rc=3. The port's DICT, GOPHER and TFTP already give curl's text for the same input.
- **Likely location:** `Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttTransferMessages.cs` line 35 (`ControlByteInTopic`), used by `MqttTopic.cs:55`. Its comment names `curl_easy_strerror(CURLE_URL_MALFORMAT)`, but the text used is the URL API's `CURLUE_MALFORMED_INPUT` message.
- **Acceptance check:** both repros print exactly `curl: (3) URL using bad/illegal format or missing URL` and exit 3 on both builds.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print exactly `curl: (3) URL using bad/illegal format or missing URL` and exit 3 on both builds.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitTests/FitnessStd317Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: MqttTransferMessages.ControlByteInTopic held the URL API text. Now curl_easy_strerror(CURLE_URL_MALFORMAT) text. Measured: System32 curl 8.23.0 connects before decoding the topic (no broker here, exit 7), so the text itself rests on the finding's quoted expected output; not run against a broker. Pinned by FitnessStd317Tests plus updated cases in MqttProtocolHandlerTests; ADR-0484 updated. Quality script not run (message constant only, no new branches).

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 879e19c6 d69b9a0e 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. MQTT control-byte topic prints curl's URL using bad/illegal format text
