---
id: GF-0152
title: On Linux, behaviour:test315 (a compressed HTTP GET) differs from curl 8.24.0 in stderr
area: behaviour
platform: linux
key: behaviour:platform-run-target-older-than-office-target
severity: Critical
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-18_1134
regression: false
items: [behaviour:test315]
touches: []
task: BL-6851
tasks: [BL-6851]
---
# GF-0152 - On Linux, behaviour:test315 (a compressed HTTP GET) differs from curl 8.24.0 in stderr

## Summary

Curl differs from upstream curl in behaviour on linux: On Linux, behaviour:test315 (a compressed HTTP GET) differs from curl 8.24.0 in stderr.

## Evidence

measurements/linux/behaviour.json of run 2026-12-16_1923 (targetVersion 8.24.0, reference curl 8.24.0 x86_64-pc-linux-gnu, OpenSSL/3.5.5) measures behaviour:test315 as gap: expected 'reference curl exits 61; stdout 0 bytes: ', actual 'stderr differs', evidence 'was match; in-process and out-of-process differ'. Keywords HTTP, HTTP GET, compressed. Windows excludes test315. The other 785 items this finding first held were filed against a stale 8.23.0 linux measurement and measure match or excluded on 8.24.0; test82 went to GF-0153. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- <8.24.0 tests/data> $TMPDIR/raw.json 315 on Linux, and compare the stderr with the reference curl's.

## Suggestion

Run test315 on Linux against Curl and the reference curl 8.24.0, find where the two stderr texts differ (both exit 61), and make Curl's the same. The gap-platforms workflow measuring it as match on linux is the proof.

## Measurements

- 2026-12-16_1923: 786 of 786 items are gaps (measured against 8.23.0's cases; the linux measurement was since redone against 8.24.0, where 1 of 1 items is a gap).
- 2026-12-17_1320: 1 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6851.
- 2026-12-17_0601: Narrowed to behaviour:test315. The linux measurement now in run 2026-12-16_1923 is against curl 8.24.0 (targetVersion 8.24.0, reference curl 8.24.0), and 785 of the 786 items measure match or excluded there; test82, which 8.24.0 removed, is filed as GF-0153 (closed) and dropped. test315 (HTTP compressed, reference curl exits 61, stdout 0 bytes) measures gap: stderr differs.
- 2026-12-18_1134: Closed: run 2026-12-18_1134 measured every item as match or excluded on linux.
