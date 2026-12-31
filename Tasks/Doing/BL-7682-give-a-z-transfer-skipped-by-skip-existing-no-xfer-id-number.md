---
id: BL-7682
title: Give a -Z transfer skipped by --skip-existing no xfer_id number
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileName.cs]
requirement: none
created: 2026-12-30
completed:
---
# BL-7682 — Give a -Z transfer skipped by --skip-existing no xfer_id number

## Goal

Under -Z, a transfer after one skipped by --skip-existing prints the xfer_id curl 8.24.0 prints.

## Context

Found while fixing BL-7672 (lane 3). Measured: curl 8.24.0 -Z --skip-existing over three URLs, the middle one skipped, prints xfer_id 0 and 1 for the other two and -1 for the skipped one. Curl (Console unit test) printed 1 for the transfer after a skipped first one under -Z: -Z numbers transfers before the skip, so TransferPerformer.ReturnTransferId cannot give the number back. Serial runs are right.

## Acceptance criteria

- [ ] A -Z --skip-existing run whose first URL is skipped prints xfer_id -1 for it and 0 for the next, in a unit test.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 53cd6267.
