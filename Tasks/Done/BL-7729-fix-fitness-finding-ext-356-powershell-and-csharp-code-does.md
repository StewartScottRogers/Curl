---
id: BL-7729
title: Fix fitness finding EXT-356: --powershell and --csharp code does not send the cookie to another host on a redirect
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/CodeGeneration]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7729 — Fix fitness finding EXT-356: --powershell and --csharp code does not send the cookie to another host on a redirect

## Goal

Generated programs never send the cookie to a host curl would not send it to.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: the cookie is a plain request field and both clients follow redirects with it. Code with a cookie now follows no redirect and a
"Left out" comment says so (ADR-2059). Commit "fix(code-generation): BL-7729".

Measured: a 302 from 127.0.0.1 to localhost. curl itself sent the cookie to the first server only; the generated `k.ps1` and `app.cs`
never contacted the second.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53254674850 passed
