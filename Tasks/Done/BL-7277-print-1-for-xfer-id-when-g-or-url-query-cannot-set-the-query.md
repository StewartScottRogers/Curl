---
id: BL-7277
title: Print -1 for %{xfer_id} when -G or --url-query cannot set the query
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/RefusedBeforeTheTransferTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-28
---
# BL-7277 — Print -1 for %{xfer_id} when -G or --url-query cannot set the query

## Goal

`%{xfer_id}` is `-1` for a transfer whose `-G` / `--url-query` query could not be set, as curl 8.24.0 prints it.

## Context

Found while working BL-7268. Measured 2026-12-23 on Windows: `curl -sS --url-query a "http://a b/" -w "[%{exitcode} %{xfer_id}|%{urlnum}]"` gives `[3 -1|0]` in curl 8.24.0 and `[3 0|0]` in Curl; for `foo://x/` curl gives `-1` with exit 1 and Curl gives `0`. `HasNoTransferNumber` in `CurlCommandRunner.FailureLines.cs` covers IPFS refusals only.

## Acceptance criteria

- [x] Both command lines print `-1` for `%{xfer_id}`, pinned by a platform-neutral unit test.
- [x] `Curl.Console` stays inside the four quality gates.

## Notes

- The behaviour was fixed by BL-7502 (76405af97a) while this task was in work; 189cbc2b05 adds the test for the four measured command lines, `-G` and `--url-query`, session lane 6, 2026-12-28.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52273091222), before the last rebase; the build and the tests of the changed areas passed on Windows after it.

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 017cf4ee 4f60acea.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
