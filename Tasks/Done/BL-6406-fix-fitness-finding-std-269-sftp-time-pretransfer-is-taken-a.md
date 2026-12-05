---
id: BL-6406
title: Fix fitness finding STD-269: SFTP `%{time_pretransfer}` is taken at login, and an MQTT subscribe that ends by timeout has early pretransfer/starttransfer values
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttProtocolHandler.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/SshPretransferAfterSftpInitTests.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitTests/MqttSubscribeTimeoutTimingsTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6406 — Fix fitness finding STD-269: SFTP `%{time_pretransfer}` is taken at login, and an MQTT subscribe that ends by timeout has early pretransfer/starttransfer values

## Goal

STD-269 from the outside fitness review of 2026-12-04T2128 no longer reproduces: SFTP `%{time_pretransfer}` is taken at login, and an MQTT subscribe that ends by timeout has early pretransfer/starttransfer values. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-269`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

This finding keeps its earlier ID (PARTLY FIXED): the earlier task for it is Done, so this task is for what remains. The report's own account of what is already fixed is in the finding below.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs per platform) · **Area:** SFTP and MQTT write-out timings
- **Now fixed:** SFTP/SCP failures (pretransfer = starttransfer = total), appconnect after a login failure, MQTT publish starttransfer = 0, MQTT retained-message starttransfer.
- **Servers:** `docker run -d --name x-sftp -p 127.0.0.1:39513:22 -v <review repo>/docker/atmoz-sftp/sftp.d:/etc/sftp.d:ro atmoz/sftp:alpine test:test:1001::upload` with `upload/up.bin` present; `eclipse-mosquitto:2.1.2-alpine` on `127.0.0.1:39528` (`listener 1883`, `allow_anonymous true`).
- **Repro:** `W="[%{exitcode}|ct=%{time_connect}|ac=%{time_appconnect}|pt=%{time_pretransfer}|st=%{time_starttransfer}|tt=%{time_total}]\n"`, then (a) `curl -s -k -o /dev/null -w "$W" sftp://test:test@127.0.0.1:39513/upload/up.bin`; (b) `curl -s -m 2 -o /dev/null -w "$W" mqtt://127.0.0.1:39528/none/x` (no retained message); (c) as (b) on `/ret/a` after `mosquitto_pub -r -t ret/a -m retained-A`.
- **Expected:** (a) Git curl 8.22.0 (REF1 has no SFTP) and WSL curl 8.18: `pt` after `ac`, after the SFTP subsystem init (e.g. `ac=0.049 pt=0.175 st=0.176`); (b) REF1 8.23.0: `pt` = `st` = total (`pt=2.011 st=2.011`); (c) REF1: `pt` ≈ total (2.01), `st=0.045`.
- **Actual (.NET):** (a) `pt` = `ac` (`ac=0.0599 pt=0.0599`), Windows and Linux; (b) `pt=0.0029 st=0.000000`; (c) `pt=0.0028` (just after CONNECT), `st` correct.
- **Likely location:** `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs`, `SshTransferClock` (`MarkTransferReady` stamped at login, should be after SFTP init/open); `Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttProtocolHandler.cs`, `StampTimings` (around line 244: a subscribe ending by timeout should stamp pretransfer, and starttransfer when nothing arrived, at completion).
- **Acceptance check:** (a) `pt` > `ac`; (b) `pt` = `st` ≈ `tt`; (c) `pt` ≈ `tt` and `st` ≈ 0.04.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] (a) `pt` > `ac`; (b) `pt` = `st` ≈ `tt`; (c) `pt` ≈ `tt` and `st` ≈ 0.04.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/SshPretransferAfterSftpInitTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 103dc2dc 34c97769 06ae493a efc6e1b7.
- 2026-12-05: curl 8.23.0 (C:\Windows\System32\curl.exe) has no SFTP, so (a) rests on the finding's Git curl 8.22.0 / WSL curl 8.18 figures (pt after ac, after SFTP init) and libssh2 order in lib/vssh (pretransfer after SSH_SFTP_INIT). Measured MQTT with curl 8.23.0 against a PowerShell loopback broker (CONNACK, SUBACK, then silence), curl -m 2 mqtt://127.0.0.1:P/r/a -w pt/st/tt: no retained message: pt=2.008862 st=2.008862 tt=2.008867 [28]; a retained message sent at once: pt=2.005238 st=0.046937 tt=2.005243 [28]. Curl before: pt=requestStarted (just after connect), st=0 for (b), pt early for (c). After: MqttProtocolHandler.StampTimings stamps a timed-out subscribe's pretransfer and posttransfer at the end, starttransfer at the first message or the end; SshProtocolHandler stamps sftp pretransfer via SftpSessionSlot.SessionReady after the subsystem starts (scp unchanged). Tests: SshPretransferAfterSftpInitTests, MqttSubscribeTimeoutTimingsTests. Ssh UnitTests 970 and Mqtt UnitTests 194 pass; build -warnaserror clean; Measure-CodeQuality for Curl.Original.Protocol.Ssh.UnitLibrary and Curl.Original.Protocol.Mqtt.UnitLibrary 0 failing members.
- 2026-12-05: Doing -> Done. SFTP pretransfer follows subsystem init; timed-out MQTT subscribe timings match curl
