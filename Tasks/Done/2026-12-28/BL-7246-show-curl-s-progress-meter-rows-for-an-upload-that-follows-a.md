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
completed: 2026-12-28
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

- [x] Both cases above show curl 8.24.0's rows, apart from times and speeds.
- [x] Focused unit tests pin both.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured again 2026-12-28 with curl 8.24.0: a followed redirect already matched (curl 8.24.0 also starts a new meter line between the requests).
- The exit 65 case now ends its hop as a redirect does, so the rows hold the bytes sent (`100 25`, chunk framing included; curl shows 20 then 25). The timer row between them is a matter of when the clock ticks (ADR-2018).

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 58e013a0 4dcb4cdd c271975f.
- 2026-12-28: Doing -> Done. CI run 52322454290 passed
