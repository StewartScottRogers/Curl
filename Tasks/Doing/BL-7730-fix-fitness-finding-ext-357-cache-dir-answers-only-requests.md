---
id: BL-7730
title: Fix fitness finding EXT-357: --cache-dir answers only requests whose --require-sct, --mldsa-verify and --dane checks the stored answer passed
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/HttpCache]
requirement: none
created: 2027-01-01
completed:
---
# BL-7730 — Fix fitness finding EXT-357: --cache-dir answers only requests whose --require-sct, --mldsa-verify and --dane checks the stored answer passed

## Goal

A cache hit never skips a certificate check the request asks for.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [ ] A focused unit test fails without the fix and passes with it.
- [ ] The finding's acceptance check in the report is met.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
