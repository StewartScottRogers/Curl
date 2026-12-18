---
id: BL-6850
title: Close GF-0151: --fail with a Retry-After past --retry-max-time prints the warning before the exit 22 error, not after it
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Console, Curl.Console.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6850 — Close GF-0151: --fail with a Retry-After past --retry-max-time prints the warning before the exit 22 error, not after it

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0151 (--fail with a Retry-After past --retry-max-time prints the warning before the exit 22 error, not after it), so a later gap analysis measures each of `behaviour:test5031` as `match`.

## Context

- Finding: GF-0151, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: Medium. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test5031`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test5031 (503 with Retry-After: 200, --retry 2 --retry-max-time 10 --fail): expected 'reference curl exits 22; stdout 0 bytes: ', actual 'stderr differs' (evidence 'was match; in-process and out-of-process differ'). Both exit 22. The reference prints 'curl: (22) The requested URL returned error: 503' and then the two 'Warning: The Retry-After: time would make this command line exceed the maximum / allowed time for retries.' lines; Curl prints the same lines with the warning first. Recorded in C:/curl-crosscheck/recorded/5031. Reproduce, once per binary: .\Record-CurlExchange.ps1 -Port 18991 -Response 'HTTP/1.1 503 BAD\r\nContent-Length: 0\r\nRetry-After: 200\r\n\r\n' -CurlArgs '--retry','2','--retry-max-time','10','--fail','http://127.0.0.1:18991/' -OutDirectory "$env:TEMP\r5031" -Curl <curl.exe>

Suggestion, copied from the finding:

In Curl.Console, print Running.AbandonedRetryWarning after the transfer's 'curl: (NN) ...' failure line. CurlCommandRunner.BodyTransfer.cs's WriteProgressAndAbandonedRetryWarningAsync writes it right after the progress meter, before the caller writes the failure line; move the warning to just after that line, and keep it right after the meter when there is no failure line (test366). curl 8.24.0's src/tool_operate.c prints the error in post_check_result and only then reaches retrycheck, whose retry_sleep writes the warning.

## Acceptance criteria

- [x] `behaviour:test5031`: Curl answers what curl 8.24.0 answers, `reference curl exits 22; stdout 0 bytes: `, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

The abandoned-Retry-After warning moved from WriteProgressAndAbandonedRetryWarningAsync to ReportAsync, after the failure line; test5031 was already in the ratchet (in-process). Unit test added. Not re-measured against the real binary.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: b172b746 1fd5de8c 28346828.
- 2026-12-16: Doing -> Done. warning prints after the curl: (22) failure line as curl 8.24.0
