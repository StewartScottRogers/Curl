---
id: BL-6848
title: Close GF-0149: telnet:// reading standard input and ended by -m says Time-out where the reference says Timeout was reached
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Telnet.UnitLibrary, Curl.Original.Protocol.Telnet.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6848 — Close GF-0149: telnet:// reading standard input and ended by -m says Time-out where the reference says Timeout was reached

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0149 (telnet:// reading standard input and ended by -m says Time-out where the reference says Timeout was reached), so a later gap analysis measures each of `behaviour:test1548` as `match`.

## Context

- Finding: GF-0149, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test1548`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test1548 (-m 1 telnet://..., standard input given, no -T): expected 'reference curl exits 28; stdout 0 bytes: ', actual 'stderr differs' (evidence 'was match; in-process and out-of-process differ'). The reference ends with 'curl: (28) Timeout was reached', Curl with 'curl: (28) Time-out'; both exit 28. The reference gave the same text on five reruns, and with empty standard input. Under -v it prints '* operation aborted by callback' before '* Time-out'; Curl prints only '* Time-out'. Recorded in C:/curl-crosscheck/recorded/1548. Reproduce, once per binary: .\Record-CurlExchange.ps1 -Port 18991 -Response '' -HoldOpenMilliseconds 1500 -CurlArgs '-sS','-m','1','telnet://127.0.0.1:18991' -OutDirectory "$env:TEMP\r1548" -Curl <curl.exe>

Suggestion, copied from the finding:

When -m ends a telnet session whose upload is standard input, report 'Timeout was reached' as the error text, and under -v write '* operation aborted by callback' before '* Time-out'. The place is TelnetProtocolHandler in Curl.Original.Protocol.Telnet.UnitLibrary (TimedOutMessage, TakeReadAsync), which needs to know the upload is still being read. The cause in curl 8.24.0: src/tool_cb_rea.c's read callback aborts once -m has passed, lib/telnet.c now acts on that abort, and src/tool_operate.c then clears the error buffer and sets exit 28, leaving the generic text. A -T file that has been sent in full returns 0 before that check, so it should keep 'Time-out'; measure that case, and libcurl without the tool's callback, before pinning either. Best done after the fix for behaviour:test1695, which changes the same upload reader.

## Acceptance criteria

- [ ] `behaviour:test1548`: Curl answers what curl 8.24.0 answers, `reference curl exits 28; stdout 0 bytes: `, so the item measures `match`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 15f1313d 1fd5de8c 28346828.
