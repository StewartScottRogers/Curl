---
id: GF-0149
title: telnet:// reading standard input and ended by -m says Time-out where the reference says Timeout was reached
area: behaviour
platform: windows
key: behaviour:telnet-max-time-message-when-reading-stdin
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test1548]
touches: [Curl.Original.Protocol.Telnet.UnitLibrary, Curl.Original.Protocol.Telnet.UnitTests]
task: BL-6848
tasks: [BL-6848]
---
# GF-0149 - telnet:// reading standard input and ended by -m says Time-out where the reference says Timeout was reached

## Summary

Curl differs from upstream curl in behaviour: telnet:// reading standard input and ended by -m says Time-out where the reference says Timeout was reached.

## Evidence

test1548 (-m 1 telnet://..., standard input given, no -T): expected 'reference curl exits 28; stdout 0 bytes: ', actual 'stderr differs' (evidence 'was match; in-process and out-of-process differ'). The reference ends with 'curl: (28) Timeout was reached', Curl with 'curl: (28) Time-out'; both exit 28. The reference gave the same text on five reruns, and with empty standard input. Under -v it prints '* operation aborted by callback' before '* Time-out'; Curl prints only '* Time-out'. Recorded in C:/curl-crosscheck/recorded/1548. Reproduce, once per binary: .\Record-CurlExchange.ps1 -Port 18991 -Response '' -HoldOpenMilliseconds 1500 -CurlArgs '-sS','-m','1','telnet://127.0.0.1:18991' -OutDirectory "$env:TEMP\r1548" -Curl <curl.exe>

## Suggestion

When -m ends a telnet session whose upload is standard input, report 'Timeout was reached' as the error text, and under -v write '* operation aborted by callback' before '* Time-out'. The place is TelnetProtocolHandler in Curl.Original.Protocol.Telnet.UnitLibrary (TimedOutMessage, TakeReadAsync), which needs to know the upload is still being read. The cause in curl 8.24.0: src/tool_cb_rea.c's read callback aborts once -m has passed, lib/telnet.c now acts on that abort, and src/tool_operate.c then clears the error buffer and sets exit 28, leaving the generic text. A -T file that has been sent in full returns 0 before that check, so it should keep 'Time-out'; measure that case, and libcurl without the tool's callback, before pinning either. Best done after the fix for behaviour:test1695, which changes the same upload reader.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6848.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
