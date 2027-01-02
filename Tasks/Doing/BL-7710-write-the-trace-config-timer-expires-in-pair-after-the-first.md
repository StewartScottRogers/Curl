---
id: BL-7710
title: Write the --trace-config timer expires-in pair after the first pollset round, as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking]
requirement: none
created: 2027-01-01
completed:
---
# BL-7710 — Write the --trace-config timer expires-in pair after the first pollset round, as curl 8.24.0 does

## Goal

The first [TIMER] [CONNECTTIMEOUT] expires in and gives multi timeout pair is written where curl writes it.

## Context

Second half of STD-564 in BL-7707. Measured on curl 8.24.0 for Windows: the pair follows the first adjust_pollset lines; Curl writes it before them.

## Acceptance criteria

- [ ] A unit test pins the order measured from curl 8.24.0 under --trace-config network.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 830279a3.
