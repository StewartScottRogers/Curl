---
id: BL-7733
title: Fix fitness finding EXT-360: signalrs refuses a negotiate redirect to http:// under --ssl-reqd or --proto-redir =https
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/SignalR]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7733 — Fix fitness finding EXT-360: signalrs refuses a negotiate redirect to http:// under --ssl-reqd or --proto-redir =https

## Goal

signalrs sends nothing over cleartext when --ssl-reqd or --proto-redir forbids it.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: `SignalRNegotiator` followed any `http` or `https` url of a negotiate response. Connections now open through `SslRequiredConnector`
(exit 64, ADR-1752) and the negotiator asks `--proto-redir` before it contacts the target (exit 1). Commit "fix(signalr): BL-7733".

Measured with the built curl against loopback servers: with either option the second server got no request (exit 64, exit 1); with
neither it got the negotiate request and the access token, as before.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53254674850 passed
