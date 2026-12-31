---
id: BL-7682
title: Give a -Z transfer skipped by --skip-existing no xfer_id number
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileName.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.TransferReport.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerParallelSkipExistingTransferIdTests.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7682 — Give a -Z transfer skipped by --skip-existing no xfer_id number

## Goal

Under -Z, a transfer after one skipped by --skip-existing prints the xfer_id curl 8.24.0 prints.

## Context

Found while fixing BL-7672 (lane 3). Measured: curl 8.24.0 -Z --skip-existing over three URLs, the middle one skipped, prints xfer_id 0 and 1 for the other two and -1 for the skipped one. Curl (Console unit test) printed 1 for the transfer after a skipped first one under -Z: -Z numbers transfers before the skip, so TransferPerformer.ReturnTransferId cannot give the number back. Serial runs are right.

## Acceptance criteria

- [x] A -Z --skip-existing run whose first URL is skipped prints xfer_id -1 for it and 0 for the next, in a unit test.

## Notes

Fixed in the commit 'fix(console): BL-7682 ...'. Cause: -Z numbers every transfer before the skip is decided, so the later return in SkipExistingOutputFileAsync came too late. ReturnTransferIdOfTransferToSkip now gives the number back before the transfer starts; no ADR (measured behaviour). Measured curl 8.24.0 on 2026-12-30: -Z --skip-existing with the first of three skipped prints ids -1, 0, 1. Curl.Console unit tests 4426 passed, 44 skipped; Curl.Console gates 0 failing. Follow-up: BL-7683.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 53cd6267.
- 2026-12-30: Doing -> Done. CI run 52894084747 passed
