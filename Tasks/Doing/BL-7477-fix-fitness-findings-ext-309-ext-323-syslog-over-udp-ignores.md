---
id: BL-7477
title: Fix fitness findings EXT-309, EXT-323: syslog over UDP ignores --interface and sends nothing to port 0
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitLibrary/Transport/Udp/SyslogUdpTransport.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7477 — Fix fitness findings EXT-309, EXT-323: syslog over UDP ignores --interface and sends nothing to port 0

## Goal

EXT-309, EXT-323 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-309 [Medium] (new): syslog over UDP silently ignores --interface and --local-port

- Confidence: Confirmed (Windows and Linux)
- Protocol/area: syslog (udp)
- Repro: UDP listener on 127.0.0.1:P. `curl -sS --interface nosuchif -d x "syslog://127.0.0.1:P/"; echo $?` ; `curl -sS --interface 192.0.2.77 -d x ...` ; `curl -v --local-port 25900 -d x "syslog://127.0.0.1:P/"`
- Expected: as with --syslog-transport tcp (exit 45 `Failed binding local connection end`; source port 25900), or an error saying the option cannot be honoured.
- Actual: exit 0, the message is sent from the default interface and a random port (`from 127.0.0.1 port 51560`).
- Likely location: SyslogUdpTransport / the datagram connector (LocalBinding not passed to IDatagramConnector.OpenAsync).
- Acceptance check: udp behaves as tcp does for both options.

### EXT-323 [Low] (new): syslog over UDP to port 0 exits 0 on Windows with nothing sent

- Confidence: Confirmed (Windows)
- Protocol/area: syslog udp
- Repro: `curl -sS -d x "syslog://127.0.0.1:0/"; echo $?`
- Expected: a failure (Linux port: `curl: (55) Send failure: Invalid argument`; tcp port 0: exit 7).
- Actual: Windows exit 0, no message can have been delivered.
- Likely location: SyslogUdpTransport (no port check).
- Acceptance check: non-zero exit on both platforms.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] EXT-309's acceptance check holds on the platforms it names.
- [ ] EXT-323's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 327cf8e3 d704e7c6 1f86c427 722cb6df c271975f 5b435bc9.
