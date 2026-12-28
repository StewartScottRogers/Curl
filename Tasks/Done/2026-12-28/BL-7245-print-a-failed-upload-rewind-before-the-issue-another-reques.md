---
id: BL-7245
title: Print a failed upload rewind before the Issue another request line under -v
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-26
---
# BL-7245 — Print a failed upload rewind before the Issue another request line under -v

## Goal

`-v` prints a failed upload rewind before "Issue another request to this URL", as curl 8.24.0 does.

## Context

Found while fixing BL-7157. Measured on 2026-12-23 with curl 8.24.0 and the built Curl: `printf stdin | curl -v --no-progress-meter -L -T - http://127.0.0.1:P/s` against a `307` with `Location: /end`, where standard input cannot be rewound (`-T -` on Linux, `-T .` on Windows).

- curl 8.24.0: `* seek callback returned error 2`, `* rewind of client reader 'cr-in' failed: 65`, then `* Issue another request to this URL: ...`.
- Curl: the "Issue another request" line first, then the two rewind lines.

Exit code 65, the `curl: (65)` line and the requests are the same. Start in `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs`, which reports the "Issue" line before it asks for the rewind failure.

## Acceptance criteria

- [x] The command above gives curl 8.24.0's `-v` lines, in its order.
- [x] A focused unit test in `Curl.Core.UnitTests` pins the order.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(core): BL-7245 ...`. Cause: the Issue line was reported before the upload was rewound. curl 8.24.0 (Windows, and Linux `curlimages/curl`) rewinds after the `--max-redirs` and URL-parse checks and before that line, and a failed rewind (65) wins over `--disallow-username-in-url` (67); Curl now does the same, compared live on Windows with `-H Expect:` (plain, `--max-redirs 0`, user-in-URL). Linux was measured for curl only. Core unit tests 2328 passed; Core gates passed over all consuming test projects, the refactored members re-checked from Core's own tests. No ADR.

## Log

- 2026-12-23: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 19151b27 7d2d9760 c271975f.
- 2026-12-26: Doing -> Done. CI run 52050918179 passed
