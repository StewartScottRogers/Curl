---
id: BL-7732
title: Fix fitness finding EXT-359: --ws-extended-connect h3 refuses --unix-socket
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/WebSocketExtendedConnect]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7732 — Fix fitness finding EXT-359: --ws-extended-connect h3 refuses --unix-socket

## Goal

--ws-extended-connect h3 with --unix-socket fails at once (exit 96) and sends nothing.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Commit b406fd38be, a471e0140d. Cause: `Http3RefusalOf` did not read `context.Http.OverUnixSocket`. Now exit 96 as `--http3-only` (ADR-1812, amended). Test in `ExtendedConnectTransferHookTests`. Built curl: the repro is exit 96 and a UDP logger gets nothing.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-02: Doing -> Done. CI run 53285970645 passed
