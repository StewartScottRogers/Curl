---
id: BL-7277
title: Print -1 for %{xfer_id} when -G or --url-query cannot set the query
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.FailureLines.cs, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-23
completed:
---
# BL-7277 — Print -1 for %{xfer_id} when -G or --url-query cannot set the query

## Goal

`%{xfer_id}` is `-1` for a transfer whose `-G` / `--url-query` query could not be set, as curl 8.24.0 prints it.

## Context

Found while working BL-7268. Measured 2026-12-23 on Windows: `curl -sS --url-query a "http://a b/" -w "[%{exitcode} %{xfer_id}|%{urlnum}]"` gives `[3 -1|0]` in curl 8.24.0 and `[3 0|0]` in Curl; for `foo://x/` curl gives `-1` with exit 1 and Curl gives `0`. `HasNoTransferNumber` in `CurlCommandRunner.FailureLines.cs` covers IPFS refusals only.

## Acceptance criteria

- [ ] Both command lines print `-1` for `%{xfer_id}`, pinned by a platform-neutral unit test.
- [ ] `Curl.Console` stays inside the four quality gates.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 017cf4ee 4f60acea.
