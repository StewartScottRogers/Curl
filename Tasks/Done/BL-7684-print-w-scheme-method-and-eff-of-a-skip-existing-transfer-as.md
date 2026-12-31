---
id: BL-7684
title: Print -w scheme, method and eff of a --skip-existing transfer as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.WriteOut.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7684 — Print -w scheme, method and eff of a --skip-existing transfer as curl does

## Goal

-w prints %{scheme}, %{method} and %{url_effective} of a --skip-existing transfer as curl 8.24.0 does.

## Context

Found during BL-7683. Measured with curl 8.24.0 on Windows, -o naming an existing file: %{scheme} is empty for every skipped transfer; %{method} is GET with -T or -F (HEAD with -I, GET with -d to a refused URL). Curl prints scheme=http (foo for foo://), PUT for -T and POST for -F with a refused URL. Ordinary -d with a good URL was read only, not measured. Start at ReportWriteOutInfo in CurlCommandRunner.WriteOut.cs.

## Acceptance criteria

- [x] A unit test shows a skipped transfer prints an empty %{scheme}, and %{method} GET with -T, -F and -d and HEAD with -I, as measured.

## Notes

Fixed in the commit `fix(console): BL-7684 ...`. Cause: a skipped transfer was not counted among those with no scheme or Referer, took its method from the request options, and printed %{url_effective} for a URL typed without a scheme. Measured with curl 8.24.0 (2026-12-30): %{scheme} and %{referer} empty; %{method} -X text, else HEAD for -I, else GET (-d, -F, -T included); %{url_effective} empty for a scheme-less URL, else normalized. Tests: CurlCommandRunnerSkipExistingWriteOutTests. No ADR: matches curl. %{url} of a scheme-less -T URL is BL-7685.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 52e1dd2e.
- 2026-12-30: Doing -> Done. CI run 52904969650 passed
