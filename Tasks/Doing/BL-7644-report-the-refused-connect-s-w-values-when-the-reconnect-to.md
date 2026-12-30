---
id: BL-7644
title: Report the refused CONNECT's -w values when the reconnect to answer a proxy's 407 fails
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-30
completed:
---
# BL-7644 — Report the refused CONNECT's -w values when the reconnect to answer a proxy's 407 fails

## Goal

When the reconnect to answer a CONNECT proxy's 407 is refused, `-w` prints curl 8.24.0's `http_connect`, `size_header` and `num_connects`.

## Context

Measured in BL-7628 on Windows: `-p --proxy-digest -U u:p -x <proxy> -w '%{http_connect} %{num_connects} %{size_header}' http://h.invalid/`, the 407 (`Connection: close`, 118 bytes) then the reconnect refused: curl prints `407 1 118`, Curl `000 0 0`; the same with `--proxy-anyauth` and Basic. BL-7641 changes the same failure for `--retry`; check it first.

## Acceptance criteria

- [ ] Curl prints curl 8.24.0's three values for that exchange, pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 068dc51a c271975f.
