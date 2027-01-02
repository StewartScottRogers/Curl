---
id: BL-7731
title: Fix fitness finding EXT-358: --npipe and --vm-socket refuse a UDP transfer instead of sending it over IP
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Features/NamedPipe, Extended/Features/VirtualMachineSocket]
requirement: none
created: 2027-01-01
completed: 2027-01-02
---
# BL-7731 — Fix fitness finding EXT-358: --npipe and --vm-socket refuse a UDP transfer instead of sending it over IP

## Goal

No datagram leaves over IP when --npipe or --vm-socket is given.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T1739.md (commit f190f8370), reviewing v1.0.3 on Windows and Linux; it gives the repro, likely location and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Commit ccff3f1c9a. Cause: both hooks replaced the stream connector only. Each now supplies a refusing datagram connector, exit 7 (ADR-2062). Tests in each feature's extension tests. Built curl: the syslog, coap, dns, tftp, webtransport and wsec h3 repros under both options are exit 7 and a UDP logger gets nothing. Seen while checking: `--ws-extended-connect h2` under `--npipe` still goes over TCP (filed as a follow-up).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-02: Doing -> Done. CI run 53258828697 passed
