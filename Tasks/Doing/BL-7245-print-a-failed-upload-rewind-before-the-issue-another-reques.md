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
completed:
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

- [ ] The command above gives curl 8.24.0's `-v` lines, in its order.
- [ ] A focused unit test in `Curl.Core.UnitTests` pins the order.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Lane 7 wrote an unbuilt, untested draft on 2026-12-26 before Stewart put syslog first: the commit `wip: unverified drafts of BL-7385 and BL-7245` on branch `lane-work/lane-7` (that branch is overwritten by lane 7's next save).

## Log

- 2026-12-23: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 19151b27 7d2d9760 c271975f.
