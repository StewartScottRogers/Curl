---
id: BL-7408
title: Steady the DoQ one-stream-per-query test that failed once on a loaded computer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns]
requirement: none
created: 2026-12-26
completed: 2026-12-27
---
# BL-7408 — Steady the DoQ one-stream-per-query test that failed once on a loaded computer

## Goal

`ResolveAsync_Rfc9250Section4_2_SendsEachQueryOnItsOwnClientBidirectionalStreamEndedWithFin` passes on a loaded computer.

## Context

Seen once by session lane 2 on 2026-12-26 in `Curl.Extension.EncryptedDns.UnitTests` during a `Measure-CodeQuality.ps1` run with other lanes building: failed after 6 s. Not seen on CI. The cause was not looked into.

## Acceptance criteria

- [x] The cause is named in Notes and the test no longer depends on the computer's load.

## Notes

- 2026-12-27, session lane 7, commit "test(dns): BL-7408": most likely cause (the original failure text was not recorded): QUIC resends a query when the acknowledgement is later than the probe timeout, as on a loaded computer, so the test server saw the stream's FIN twice and the test channel recorded {0,4,0}. `DoqTestChannel` now answers a stream sent again and records it once; `ResolveAsync_EveryDatagramArrivingTwice_RecordsEachQueryOnce` delivers every datagram twice, so it needs no timer (without the fix it recorded 4 queries). EncryptedDns: 152 passed, format clean.

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 6e02aa52.
- 2026-12-27: Doing -> Done. CI run 52178844630 passed
