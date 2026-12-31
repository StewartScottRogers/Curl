---
id: GF-0143
title: The reference cross-check compares elapsed -w times byte for byte, so a case printing them can never match
area: behaviour
platform: windows
key: behaviour:cross-check-compares-elapsed-write-out-times
severity: Low
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test1697]
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
task: BL-6842
tasks: [BL-6842]
---
# GF-0143 - The reference cross-check compares elapsed -w times byte for byte, so a case printing them can never match

## Summary

Curl differs from upstream curl in behaviour: The reference cross-check compares elapsed -w times byte for byte, so a case printing them can never match.

## Evidence

test1697: expected 'reference curl exits 0; stdout 45 bytes: pre=0.001217\x0D\x0Apost=0.001217\x0D\x0Astart=0.005254\x0D\x0A', actual 'stdout differs at byte 7' (evidence 'was match; in-process and out-of-process differ'). Curl printed pre=0.074662, post=0.080553, start=0.087691. All six values are non-zero, which is all the case's <stripfile> and <verify> ask, and the case passes in process. The digits are elapsed times and change on every run of either binary. Reproduce: powershell -NoProfile -File Gap/Tools/Measure-ReferenceCrossCheck.ps1 with the run's work-windows/behaviour-unchecked.json and Curl.Console build, then compare C:/curl-crosscheck/recorded/1697.

## Suggestion

No Curl product change is needed: Curl already sets the three timers after a successful transfer, as curl 8.24.0 does. The cross-check has to stop comparing elapsed times, either by applying the case's own <stripfile> to both outputs or by replacing non-zero %{time_*} values with one token, as it already does for 'after <n> ms'. That is gap office work for an interactive session, in Measure-ReferenceCrossCheck.ps1. If the case expander has to hand over the <stripfile> rules, expose them from Curl.Conformance.UnitLibrary's upstream case parser.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6842.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
