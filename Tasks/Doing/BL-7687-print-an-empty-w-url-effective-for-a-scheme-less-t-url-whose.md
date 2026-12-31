---
id: BL-7687
title: Print an empty -w url_effective for a scheme-less -T URL whose upload file cannot be opened
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs]
requirement: none
created: 2026-12-30
completed:
---
# BL-7687 — Print an empty -w url_effective for a scheme-less -T URL whose upload file cannot be opened

## Goal

-w %{url_effective} of a transfer whose -T file cannot be opened is empty when the URL was typed without a scheme, as curl 8.24.0 does.

## Context

Found during BL-7685. Measured on Windows with curl 8.24.0: `-s -w [%{url_effective}] -T missing.txt 127.0.0.1:1/` prints `[]` and exits 26; Curl prints `[http://127.0.0.1:1/missing.txt]`. With `http://` typed, both print the URL. Start at RequestUrlOf in CurlCommandRunner.WriteOut.cs.

## Acceptance criteria

- [ ] A unit test shows %{url_effective} is empty for an unreadable -T file and a URL typed without a scheme, and the rewritten URL when the scheme was typed, as measured with curl 8.24.0.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: c72e2dff.
