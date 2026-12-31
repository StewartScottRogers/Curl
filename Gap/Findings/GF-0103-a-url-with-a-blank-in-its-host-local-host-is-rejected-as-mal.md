---
id: GF-0103
title: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'
area: behaviour
platform: windows
key: behaviour:url-blank-in-host-message
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-02_1655
closed: 2026-12-06_1744
regression: true
items: [behaviour:test423]
touches: [Curl.Protocol.Abstractions.UnitLibrary, Curl.Protocol.Abstractions.UnitTests]
task: BL-6477
tasks: [BL-6256, BL-6477]
---
# GF-0103 - A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'

## Summary

Curl differs from upstream curl in behaviour: A URL with a blank in its host ('local host') is rejected as 'Malformed input to a URL function' where curl 8.23.0 says 'Bad hostname'.

## Evidence

Cross-check (was match; in-process and out-of-process differ), actual 'stderr differs'. Expected 'reference curl exits 0; stdout 134 bytes'; stdout and the exit code match. For the URL argument "local host", the reference writes 'curl: (3) URL rejected: Bad hostname' and Curl writes 'curl: (3) URL rejected: Malformed input to a URL function'. Reproduce: Record-CurlExchange.ps1 with test423's command line (tests/data/test423).

## Suggestion

In Curl.Protocol.Abstractions.UnitLibrary/CurlUrlParser.cs, stop IsMalformedInput from rejecting a blank that sits inside the authority's host. Let the host check reject it as CurlUrlRejection.BadHostname, as curl 8.23.0's urlapi does. Keep MalformedInput for a blank in the scheme, user info, path, query or fragment. Check that Curl.Engine.UnitLibrary/ManagedCurlUrlHandle (HoldsDisallowedSpace) still agrees with libtest 1560's tables.

## Measurements

- 2026-12-02_1655: 1 of 1 items are gaps.
- 2026-12-03_1440: 1 of 1 items are gaps.
- 2026-12-03_1618: 0 of 1 items are gaps.
- 2026-12-03_1909: 0 of 1 items are gaps.
- 2026-12-03_2150: 0 of 1 items are gaps.
- 2026-12-06_1618: 1 of 1 items are gaps.
- 2026-12-06_1744: 0 of 1 items are gaps.
- 2026-12-11_1627: 0 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-02_1655: Opened by gap-behaviour.
- 2026-12-02_1821: Filed BL-6256.
- 2026-12-03_1618: Closed: run 2026-12-03_1618 measured every item as match or excluded on windows.
- 2026-12-06_1618: Reopened as a regression: run 2026-12-06_1618 measured behaviour:test423 as gap again on windows.
- 2026-12-06_1742: Filed BL-6477.
- 2026-12-06_1744: Closed: run 2026-12-06_1744 measured every item as match or excluded on windows.
