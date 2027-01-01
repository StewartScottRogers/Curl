---
id: BL-7716
title: Fix fitness finding EXT-350: coaps ends at --connect-timeout
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Coap]
requirement: none
created: 2027-01-01
completed:
---
# BL-7716 — Fix fitness finding EXT-350: coaps ends at --connect-timeout

## Goal

A coaps handshake that gets no answer ends at --connect-timeout.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0811.md (commit c5ee4330f), reviewing v1.0.2, Windows only; it gives the repro and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [ ] A focused unit test fails without the fix and passes with it.
- [ ] The finding's acceptance check in the report is met.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
