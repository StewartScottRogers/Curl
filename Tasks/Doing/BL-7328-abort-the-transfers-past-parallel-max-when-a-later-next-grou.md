---
id: BL-7328
title: Abort the transfers past --parallel-max when a later --next group mixes -d with -I under -Z
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.RefusedNextGroup.cs, Hosts/Curl/Curl.Console.UnitTests/NextGroupMethodConflictTests.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7328 — Abort the transfers past --parallel-max when a later --next group mixes -d with -I under -Z

## Goal

`-Z --parallel-max 1 A B --next -I -d c C` performs, fails and reports the transfers as curl 8.24.0 does.

## Context

Found by BL-7321 (ADR-1911). Measured on Windows: curl 8.24.0 requests only A, writes `[0 0 0 0]` then `[42 1 1 0]` for B with
`curl: (42) Transfer aborted due to critical error in another transfer`, and exits 2. Curl requests A and B and both succeed.
Only the two-URL, `--parallel-max 1` case was measured. Code: `CurlCommandRunner.RefusedNextGroup.cs`.

## Acceptance criteria

- [ ] With the arguments in the Goal, Curl makes the requests and writes the stdout, stderr and exit code curl 8.24.0 does.
- [ ] A focused unit test in `Curl.Console.UnitTests` pins it.

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b7c33d0b 39a9cb7f.
