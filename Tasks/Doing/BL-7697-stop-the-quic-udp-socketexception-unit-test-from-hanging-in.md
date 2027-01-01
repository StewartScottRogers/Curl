---
id: BL-7697
title: Stop the QUIC UDP SocketException unit test from hanging in CI
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitTests]
requirement: none
created: 2027-01-01
completed:
---
# BL-7697 — Stop the QUIC UDP SocketException unit test from hanging in CI

## Goal

The QUIC unit test about a UDP socket's SocketException cannot hang.

## Context

DarkFactory/SessionLanes/Handover.md, 2026-12-31: the test hung for 2 minutes in CI on commit 41c31d2c3a and passed on the next commit.

## Acceptance criteria

- [ ] The Notes name the race that let the test wait for ever.
- [ ] The test waits on nothing that can be missed and passes 200 runs in a row.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 908ae86d 97bac394.
