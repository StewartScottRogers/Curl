---
id: BL-6229
title: Fix fitness finding STD-269: SFTP/SCP and MQTT -w timings differ from curl (pretransfer/starttransfer on failure, appconnect after a login failure, MQTT starttransfer)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs, Curl.Original.Protocol.Mqtt.UnitLibrary/MqttProtocolHandler.cs, Curl.Original.Protocol.Ssh.UnitTests/SshTransferTimingFailureTests.cs, Curl.Original.Protocol.Mqtt.UnitTests/MqttStartTransferTimingTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6229 — Fix fitness finding STD-269: SFTP/SCP and MQTT -w timings differ from curl (pretransfer/starttransfer on failure, appconnect after a login failure, MQTT starttransfer)

## Goal

STD-269 from the outside fitness review of 2026-12-02T1448 no longer reproduces: SFTP/SCP and MQTT -w timings differ from curl (pretransfer/starttransfer on failure, appconnect after a login failure, MQTT starttransfer). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs each; Linux checked against REF2) · **Area:** SFTP/SCP and MQTT write-out, both platforms.
- **Servers:** `atmoz/sftp:alpine` on `127.0.0.1:45222` (user `test:test`, `upload/ep.txt`); `curlreview/asyncssh:1 -e HOSTKEY=rsa` on `127.0.0.1:45223`; `eclipse-mosquitto:2.1.2-alpine` (`listener 1883`, `allow_anonymous true`) on `127.0.0.1:45883`, after `mosquitto_pub -t ret/a -m retained-A -r`.
- **Repro** (with `W="[%{exitcode}|ct=%{time_connect}|ac=%{time_appconnect}|pt=%{time_pretransfer}|st=%{time_starttransfer}|tt=%{time_total}]\n"`):
  - (a) `curl -s -k -o /dev/null -w "$W" sftp://test:test@127.0.0.1:45222/upload/nope` (also `scp://test:test@127.0.0.1:45223/nope`)
  - (b) `curl -s -k -o /dev/null -w "$W" sftp://test:wrong@127.0.0.1:45222/upload/ep.txt`
  - (c) `curl -s -m 2 -o /dev/null -w "$W" mqtt://127.0.0.1:45883/ret/a`
  - (d) `curl -s -m 2 -d hi -o /dev/null -w "$W" mqtt://127.0.0.1:45883/pub/a`
- **Expected:** (a) REF1 8.22: `pt` and `st` equal the total (e.g. `pt=0.291119|st=0.291119|tt=0.291122`). (b) both references: `ac` ≈ `ct` (e.g. `ct=0.000948|ac=0.000950`). (c) both references: `st` is when the retained PUBLISH arrived (e.g. `st=0.0448`). (d) both references: `st=0.000000`.
- **Actual (.NET):** (a) `pt=0.000000|st=0.000000`; (b) `ac=0.000000`; (c) `pt` and `st` both equal the moment after CONNECT (`0.0042`); (d) `st` equals `pt` (`0.0029`). On successful SFTP downloads the port's `pt` equals `ac` (end of the SSH handshake); in both references `pt` comes later, after SFTP init.
- **Likely location:** SSH: `Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs`, `SshTransferClock.Stamp` (~line 565; it drops `authenticated` on an auth failure). MQTT: `Curl.Original.Protocol.Mqtt.UnitLibrary/MqttProtocolHandler.cs`, `StampTimings` (~line 244), which passes `requestStarted` as `starttransfer`.
- **Acceptance check:** (a) prints `pt` = `st` ≈ `tt`; (b) prints `ac` ≈ `ct`, not 0; (c) prints `st` at the PUBLISH arrival (about 0.04 s, greater than the connect time); (d) prints `st=0.000000`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] (a) prints `pt` = `st` ≈ `tt`; (b) prints `ac` ≈ `ct`, not 0; (c) prints `st` at the PUBLISH arrival (about 0.04 s, greater than the connect time); (d) prints `st=0.000000`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Ssh.UnitTests/SshTransferTimingFailureTests.cs`, `Curl.Original.Protocol.Mqtt.UnitTests/MqttStartTransferTimingTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 3cb0c2a9 381c2b68 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. STD-269 fixed: failed SFTP/SCP transfers report pt=st=total, refused login ac=ct, MQTT st at first PUBLISH; measured against curl 8.23.0
