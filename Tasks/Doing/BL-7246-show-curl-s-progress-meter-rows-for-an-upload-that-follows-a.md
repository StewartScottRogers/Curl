---
id: BL-7246
title: Show curl's progress meter rows for an upload that follows a redirect
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.ProgressMeter.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7246 — Show curl's progress meter rows for an upload that follows a redirect

## Goal

The progress meter of an upload that follows a redirect shows the rows curl 8.24.0 shows.

## Context

Found while fixing BL-7157. Measured on 2026-12-23 with curl 8.24.0 and the built Curl, standard error redirected to a file: `curl -L -T . http://127.0.0.1:P/s` against a `307` with `Location: /end`.

- When the transfer ends with exit 65 because standard input cannot be rewound, curl's last rows hold the bytes uploaded (`100 15 ... 15`); Curl prints only the first, all-zero row.
- When the redirect is followed, Curl starts a new meter line between the two requests; curl does not.

Exit codes, bodies and requests are the same. Measure again before pinning: the meter's speed columns vary from run to run.

## Acceptance criteria

- [ ] Both cases above show curl 8.24.0's rows, apart from times and speeds.
- [ ] Focused unit tests pin both.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 58e013a0 4dcb4cdd c271975f.
