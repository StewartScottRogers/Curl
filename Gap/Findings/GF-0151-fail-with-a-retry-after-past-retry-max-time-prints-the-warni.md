---
id: GF-0151
title: --fail with a Retry-After past --retry-max-time prints the warning before the exit 22 error, not after it
area: behaviour
platform: windows
key: behaviour:retry-after-warning-before-fail-error
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test5031]
touches: [Curl.Console, Curl.Console.UnitTests]
task: BL-6850
tasks: [BL-6850]
---
# GF-0151 - --fail with a Retry-After past --retry-max-time prints the warning before the exit 22 error, not after it

## Summary

Curl differs from upstream curl in behaviour: --fail with a Retry-After past --retry-max-time prints the warning before the exit 22 error, not after it.

## Evidence

test5031 (503 with Retry-After: 200, --retry 2 --retry-max-time 10 --fail): expected 'reference curl exits 22; stdout 0 bytes: ', actual 'stderr differs' (evidence 'was match; in-process and out-of-process differ'). Both exit 22. The reference prints 'curl: (22) The requested URL returned error: 503' and then the two 'Warning: The Retry-After: time would make this command line exceed the maximum / allowed time for retries.' lines; Curl prints the same lines with the warning first. Recorded in C:/curl-crosscheck/recorded/5031. Reproduce, once per binary: .\Record-CurlExchange.ps1 -Port 18991 -Response 'HTTP/1.1 503 BAD\r\nContent-Length: 0\r\nRetry-After: 200\r\n\r\n' -CurlArgs '--retry','2','--retry-max-time','10','--fail','http://127.0.0.1:18991/' -OutDirectory "$env:TEMP\r5031" -Curl <curl.exe>

## Suggestion

In Curl.Console, print Running.AbandonedRetryWarning after the transfer's 'curl: (NN) ...' failure line. CurlCommandRunner.BodyTransfer.cs's WriteProgressAndAbandonedRetryWarningAsync writes it right after the progress meter, before the caller writes the failure line; move the warning to just after that line, and keep it right after the meter when there is no failure line (test366). curl 8.24.0's src/tool_operate.c prints the error in post_check_result and only then reaches retrycheck, whose retry_sleep writes the warning.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6850.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
