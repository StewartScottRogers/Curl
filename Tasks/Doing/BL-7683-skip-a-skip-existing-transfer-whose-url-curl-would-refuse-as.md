---
id: BL-7683
title: Skip a --skip-existing transfer whose URL curl would refuse, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.BodyTransfer.cs]
requirement: none
created: 2026-12-30
completed:
---
# BL-7683 — Skip a --skip-existing transfer whose URL curl would refuse, as curl does

## Goal

A transfer whose -o file exists is skipped under --skip-existing even when its URL would be refused, as curl 8.24.0 does.

## Context

Found during BL-7682. Measured with curl 8.24.0 (-w '%{urlnum} %{xfer_id} %{exitcode}', -o naming an existing file): http://127.0.0.1:99999999/ serially prints 0 -1 0, exit 0; under -Z the same URL, and http://u@127.0.0.1:1/ with --disallow-username-in-url, are skipped too and the next transfer takes xfer_id 0. Read only, not run: Curl parses the URL before TransferWithBodyAsync checks the file, so it refuses (exit 3 or 67), and ReturnTransferIdOfTransferToSkip needs a parsed URL.

## Acceptance criteria

- [ ] A unit test shows --skip-existing with an existing -o file and a URL with port 99999999 exits 0 and reports xfer_id -1, serially and under -Z.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 982b9100.
