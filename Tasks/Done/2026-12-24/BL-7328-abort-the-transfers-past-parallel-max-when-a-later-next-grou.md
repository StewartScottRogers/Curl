---
id: BL-7328
title: Abort the transfers past --parallel-max when a later --next group mixes -d with -I under -Z
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.RefusedNextGroup.cs, Hosts/Curl/Curl.Console.UnitTests/NextGroupMethodConflictTests.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.UrlGlobbing.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerParallelTests.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7328 — Abort the transfers past --parallel-max when a later --next group mixes -d with -I under -Z

## Goal

`-Z --parallel-max 1 A B --next -I -d c C` performs, fails and reports the transfers as curl 8.24.0 does.

## Context

Found by BL-7321 (ADR-1911). Measured on Windows: curl 8.24.0 requests only A, writes `[0 0 0 0]` then `[42 1 1 0]` for B with
`curl: (42) Transfer aborted due to critical error in another transfer`, and exits 2. Curl requests A and B and both succeed.
Only the two-URL, `--parallel-max 1` case was measured. Code: `CurlCommandRunner.RefusedNextGroup.cs`.

## Acceptance criteria

- [x] With the arguments in the Goal, Curl makes the requests and writes the stdout, stderr and exit code curl 8.24.0 does.
- [x] A focused unit test in `Curl.Console.UnitTests` pins it.

## Notes

- Cause: past --parallel-max every earlier transfer was performed. Curl now performs all but the last --parallel-max and aborts those with exit 42, the run exiting 2 (ADR-1930). A group refused for having no URL takes the same path, measured the same.
- Measured: %{num_connects} of an aborted transfer is 1 in most curl runs and 0 in some, and curl sometimes sends an aborted transfer's request; Curl prints 1 and sends none.
- Updated CurlCommandRunnerParallelTests, whose test pinned the old behaviour. Commit: the fix(console) BL-7328 commit. Console 4012 and Conformance 4713 passed; Curl.Console 100/100, 0 failing members; built curl compared with curl 8.24.0.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b7c33d0b 39a9cb7f.
- 2026-12-24: Doing -> Done. CI run 51637626995 passed
