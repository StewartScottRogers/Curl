---
id: BL-7484
title: Fix fitness findings EXT-321, EXT-322, EXT-325, EXT-326: syslog retry, progress, --url-query and timing differences
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Syslog, Transfer/Engine/Curl.Engine.UnitLibrary, Transfer/Engine/Curl.Engine.UnitTests, Protocols/Abstractions, Hosts/Curl/Curl.Console/RateLimitedUploadStream.cs, Hosts/Curl/Curl.Console/RewindableRateLimitedUploadStream.cs, Hosts/Curl/Curl.Console.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7484 — Fix fitness findings EXT-321, EXT-322, EXT-325, EXT-326: syslog retry, progress, --url-query and timing differences

## Goal

EXT-321, EXT-322, EXT-325, EXT-326 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-321 [Low] (new): --retry with -T - on syslog drops the lines already read and sends a partial line, exit 0

- Confidence: Confirmed
- Protocol/area: syslog tcp
- Repro: mock that resets the first TCP connection (SO_LINGER 0) after reading 100 bytes and records the second. `(echo a; sleep 1; echo b; sleep 1; echo c) | curl -sS --retry 2 --retry-all-errors --retry-delay 1 -T - --syslog-transport tcp "syslog://127.0.0.1:P/?host=h&time=-"`; also `cat big.txt | curl ... -T - ...` with a 1.4 MB file of numbered lines.
- Expected: either every line is resent, or the retry is refused (the upload cannot be rewound).
- Actual: `curl: (55) Send failure: Connection was reset`, then exit 0. Second connection got only `c` (a, b lost); in the file case it began in mid-line (`... - - - ine 240 xxx`), sent as a message. A named -T file is resent whole and is correct.
- Likely location: SyslogUploadLineReader over a non-seekable upload; the retry loop does not refuse it.
- Acceptance check: the pipe case either delivers a, b, c or exits non-zero.

### EXT-322 [Low] (new): syslog transfers report nothing uploaded in the progress meter and no sent data in --trace

- Confidence: Confirmed
- Protocol/area: syslog, syslogs
- Repro: `curl -T big.txt --syslog-transport tcp "syslog://127.0.0.1:P/"` (meter on) ; `curl -sS --trace-ascii - -d hello --syslog-transport tcp "syslog://127.0.0.1:P/"`
- Expected: the meter counts the 1.4 MB sent, and the trace has `=> Send data, N bytes` blocks, as mqtt:// and dict:// do.
- Actual: the meter's final line is all zeros (`0 0 0 0 0 0 0 0 ... 0`) although `-w %{size_upload}` prints 1408894; the trace holds only `Trying` and `Established connection`.
- Likely location: SyslogProtocolHandler never reports progress or sent data to context.Progress / context.Events.
- Acceptance check: meter shows the upload size and the trace shows the bytes sent.

### EXT-325 [Low] (new): syslog --url-query values reach the message with + in place of spaces

- Confidence: Confirmed
- Protocol/area: syslog query
- Repro: UDP listener on P. `curl -sS --url-query "app=my app" -d x "syslog://127.0.0.1:P/?host=h&time=-"` ; `curl -sS -g --url-query 'sd=[a@1 k="a b"]' -d x "syslog://127.0.0.1:P/?host=h&time=-"`
- Expected: --url-query's own encoding is undone (a space in app is then refused with exit 3, and sd with a parameter works).
- Actual: first exits 0 and sends `<13>1 - h my+app - - - x`; second is exit 3 `RFC 5424 does not allow "[a@1+k="a+b"]"`. ADR-1971 says values are only percent-decoded, but curl's --url-query writes a space as +, so sd with any parameter cannot be given that way.
- Likely location: SyslogQuery.ValuesOf / UrlPercentDecoding.
- Acceptance check: the sd case sends `[a@1 k="a b"]`, the app case exits 3.

### EXT-326 [Low] (new): %{time_appconnect} is 0 and %{time_pretransfer} equals %{time_connect} for syslogs

- Confidence: Confirmed
- Protocol/area: syslogs write-out
- Repro: TLS listener on P. `curl -sS -k -d x "syslogs://127.0.0.1:P/" -w '%{time_appconnect} %{time_pretransfer} %{time_connect}'`
- Expected: appconnect is the handshake time, as rediss:// and stomps:// report against the same listener (0.044, 0.041).
- Actual: `0.000000 0.004640 0.004640`.
- Likely location: SyslogTlsTransport (handshake not reported to the transfer's timing).
- Acceptance check: a non-zero time_appconnect greater than time_connect.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-321's acceptance check holds on the platforms it names.
- [x] EXT-322's acceptance check holds on the platforms it names.
- [x] EXT-325's acceptance check holds on the platforms it names.
- [x] EXT-326's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Build, fast tests and the four quality gates proven by GitHub CI run 52224958799 (success), which held this task's commits and the branch tests added for the gates.

- EXT-321: the engine's ReadCountingStream hid that standard input was read; it now forwards that (IRewindableUpload.HasBeenRead). A pipe retry ends 65; a redirected file is rewound and sent whole.
- EXT-322: each frame is reported as sent data and the upload bytes to the meter. EXT-325: + is a space in every query value but time. EXT-326: fixed by BL-7466, which moved the handshake into the connector.
- Checked on Windows and Linux against servers on this computer: pipe retry (slow and 1.4 MB), meter, trace, the two --url-query cases, time_appconnect above time_connect.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 1dd9a446 2b41a9a2 8bdd26f2 1def45ed 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52232744538 passed
