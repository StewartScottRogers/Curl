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
completed: 2026-12-30
---
# BL-7687 — Print an empty -w url_effective for a scheme-less -T URL whose upload file cannot be opened

## Goal

-w %{url_effective} of a transfer whose -T file cannot be opened is empty when the URL was typed without a scheme, as curl 8.24.0 does.

## Context

Found during BL-7685. Measured on Windows with curl 8.24.0: `-s -w [%{url_effective}] -T missing.txt 127.0.0.1:1/` prints `[]` and exits 26; Curl prints `[http://127.0.0.1:1/missing.txt]`. With `http://` typed, both print the URL. Start at RequestUrlOf in CurlCommandRunner.WriteOut.cs.

## Acceptance criteria

- [x] A unit test shows %{url_effective} is empty for an unreadable -T file and a URL typed without a scheme, and the rewritten URL when the scheme was typed, as measured with curl 8.24.0.

## Notes

Fixed in 0a24ee9080. Measured with curl 8.24.0: every transfer never performed (-T or -F unopenable, form encoder, -C beside a body, -Z abandoned or never added) prints an empty url_effective without a typed scheme. Also fixed there: the -C refusal now prints no scheme and conn_id and xfer_id -1. The BL-6163 test expected url_effective as given for a scheme-less URL; 8.24.0 prints it empty. Touched RunningTransferState.cs, CurlCommandRunner.ContinueAtRefusal.cs and tests beyond touches. Console 4478 and Conformance 4725 passed, gates 0 failing. No ADR.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: c72e2dff.
- 2026-12-30: Doing -> Done. CI run 52914159195 passed
