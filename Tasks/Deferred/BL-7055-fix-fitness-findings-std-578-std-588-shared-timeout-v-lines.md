---
id: BL-7055
title: Fix fitness findings STD-578, STD-588: shared timeout -v lines, MQTT write-out, and Linux --speed-time on uploads
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferPerformer.cs, Transfer/Engine/Curl.Engine.UnitLibrary/AbortedHeadRecordingTransferEvents.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpProtocolHandler.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ProtocolHandler.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.UrlSetup.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7055 — Fix fitness findings STD-578, STD-588: shared timeout -v lines, MQTT write-out, and Linux --speed-time on uploads

## Goal

Findings STD-578, STD-588 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-578: Shared `-v` and write-out differences, plus MQTT

- **Severity / confidence:** Low, Confirmed. **Platform:** Windows and Linux.

1. When `-m` or `-Y`/`-y` ends a transfer, `-v` lacks curl's `* Operation timed out after ...` (or `* Operation too slow ...`) and `* closing connection #0` lines, or says `shutting down`. Seen on DICT, GOPHER, TFTP, SFTP, HTTP (`-Y`/`-y`), WebSocket, SMTP, IMAP and POP3, so one shared cause in `Transfer/Engine` or `LowSpeedWatchdog.cs` is likely.
2. `%{size_request}` is 0 on failed DICT and GOPHER transfers; curl reports the bytes sent.
3. MQTT through a proxy that never answers: `%{num_connects}` is 0 (curl 1). With an HTTP proxy, `%{size_request}` is the CONNECT size (curl 0).
4. `--proto-default mqtt` lacks `* Applied default protocol 'mqtt'`.
5. MQTT reading a reply in pieces prints extra `EEEE AAAAGAIN` lines.

- **Acceptance:** the outputs equal curl 8.24.0's.

### STD-588: on Linux `--speed-time` ends a stalled upload about 12 s earlier than curl

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** `-Y`/`-y` on uploads (SMTP and IMAP; HTTP `-T` too). **Platform:** Linux.
- **Server:** accepts the upload and stops reading.
- **Repro:** `curl -sS -Y 1 -y 2 -m 60 --mail-from a@b --mail-rcpt c@d -T big.bin smtp://127.0.0.1:P/h -w "[%{exitcode} %{time_total}]\n"` with a 30 MB file.
- **Expected** (three Linux 8.24 builds): `[28 20.07]`, and about 23 s with `-y 5`. If the server resumes after 12 s the upload succeeds.
- **Actual:** `[28 8.00]`, and about 11 s with `-y 5`. The upload that resumes after 12 s fails with exit 28.
- **Note:** Windows matches its reference (8 s and 11 s).
- **Source:** `Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs`. I did not find why curl waits longer on Linux.
- **Acceptance check:** the server that pauses 12 s receives the whole message and curl exits 0.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-578's acceptance check holds on the platforms it names.
- [ ] STD-588's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-23 (lane 7), partly done. Fixed: STD-578 items 1 and 2 for DICT and GOPHER (closing line after the timeout line, and `%{size_request}` 41 and 3, as curl 8.24.0 measured on Windows).
- Left, all seen again on Windows against curl 8.24.0: (1) HTTP `-Y`/`-y` lacks `Operation too slow` and `closing connection #0` lines; MQTT `-m` says `shutting down` where curl says `closing`; TFTP, SFTP, WebSocket, SMTP, IMAP and POP3 not re-measured. The engine writes the two lines when the handler puts `Curl.Engine.ClosingConnectionLine` on the cancellation, as the DICT and GOPHER handlers now do. (3) MQTT through a silent HTTP proxy: `num_connects` 0 (curl 1), `size_request` 112 (curl 0). Through a silent SOCKS5 proxy the Windows run differs more (curl exit 6, Curl exit 28). (4) `--proto-default mqtt` lacks `* Applied default protocol 'mqtt'`. (5) not re-measured.
- STD-588 not looked at: it needs a Linux curl 8.24.0 to measure against.
- The `touches` list needs the protocol libraries named above before the next claim.

- 2026-12-23 (lane 7, second claim). Commit d4217d3e22 does the rest of STD-578 that was measured against curl 8.24.0 on Windows: closing lines for HTTP -Y, SMTP/IMAP/POP3 -m at the greeting and MQTT -m; MQTT is never speed-checked; through a silent proxy MQTT reports num_connects 1, and no CONNECT counts in size_request; --proto-default writes its -v line; a stalled PUBLISH writes `mqtt_doing: state [6]` and `EEEE AAAAGAIN` once a second rather than at once. TFTP matches already; WebSocket is BL-7117; SFTP and STD-588 are filed as their own tasks (STD-588 was measured on Linux, see it). Unit tests failed before the fix and pass after; all changed libraries inside the gates. The STD-578 and STD-588 boxes stay unticked because SFTP, WebSocket and STD-588 are in those tasks.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 8b8af35d f3b7de3b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Backlog. Partly done: DICT and GOPHER fixed; the rest of STD-578 and all of STD-588 remain (see Notes)
- 2026-12-23: Backlog -> Doing. Criteria at claim: 8b8af35d f3b7de3b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Deferred. Claimed twice: the rest is BL-7117 (WebSocket), BL-7219 (STD-588) and BL-7222 (SFTP); nothing is left to do here (ADR-1155)
