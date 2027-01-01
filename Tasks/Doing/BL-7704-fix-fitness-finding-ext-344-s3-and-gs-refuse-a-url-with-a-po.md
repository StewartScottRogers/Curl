---
id: BL-7704
title: Fix fitness finding EXT-344: s3 and gs refuse a URL with a port instead of sending to the cloud
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/S3, Extended/Protocols/GoogleCloudStorage]
requirement: none
created: 2027-01-01
completed:
---
# BL-7704 — Fix fitness finding EXT-344: s3 and gs refuse a URL with a port instead of sending to the cloud

## Goal

s3://host:port/ and gs://host:port/ exit 3 and open no connection.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [ ] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [ ] The finding's acceptance check in the report is met.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
