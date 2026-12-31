---
id: GF-0153
title: test82, which curl 8.24.0 removed, was still measured on Linux because the run used 8.23.0's cases
area: behaviour
platform: linux
key: behaviour:case-removed-in-newer-target
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_0601
regression: false
items: [behaviour:test82]
touches: []
task: BL-6852
tasks: [BL-6852]
---
# GF-0153 - test82, which curl 8.24.0 removed, was still measured on Linux because the run used 8.23.0's cases

## Summary

Curl differs from upstream curl in behaviour on linux: test82, which curl 8.24.0 removed, was still measured on Linux because the run used 8.23.0's cases.

## Evidence

test82 (an HTTP proxy that requires NTLM, sent Basic): expected 'reference curl exits 0; stdout 0 bytes: ', actual 'request differs at byte 136', evidence 'was match; in-process and out-of-process differ'. Byte 136 is the minor version digit of User-Agent: curl/8.23.0 against curl/8.24.0. The case is in 8.23.0's tests/data and not in 8.24.0's, whose RELEASE-NOTES say 'NTLM: drop support [162]'. Reproduce: Test-Path "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data/test82" prints False.

## Suggestion

Make no change to Curl's product code. The cause is the same stale target as behaviour:platform-run-target-older-than-office-target. It is a separate group because a run against 8.24.0 will not measure test82 at all, and Write-GapFindings.ps1 does not close a finding on an absent item; kept in the large group, it would hold that finding open. Reject or close this finding by hand, or teach Write-GapFindings.ps1 to close an item whose case the target release no longer has. Explained by ADR-1641 and ADR-1642: the move to 8.24.0 and NTLM leaving Curl's own behaviour.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-18_1134: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-18_2049: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-28_2044: 0 of 1 items are gaps. 1 not in this run's measurement.
- 2026-12-31_0906: 0 of 1 items are gaps. 1 not in this run's measurement.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6852.
- 2026-12-17_0601: Closed by hand on evidence, not by a measurement: the case was removed upstream in 8.24.0 (tests/data/test82 at tag curl-8_24_0 returns 404 and exists at curl-8_23_0), and the 8.24.0 re-measure of linux has no behaviour:test82 item, so the tool can never close it. The finding's own Suggestion named this route; no Curl code change is owed.
