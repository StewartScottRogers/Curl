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
completed: 2027-01-01
---
# BL-7704 — Fix fitness finding EXT-344: s3 and gs refuse a URL with a port instead of sending to the cloud

## Goal

s3://host:port/ and gs://host:port/ exit 3 and open no connection.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0150.md (commit 34656a5c1), reviewing v1.0.2; read it with gh api repos/StewartScottRogers/Surly/contents/<path>. The report gives the command, expected and actual.

## Acceptance criteria

- [x] A focused unit test reproduces the finding, failing without the fix and passing with it, or the Notes prove it no longer reproduces.
- [x] The finding's acceptance check in the report is met.

## Notes

Cause: `BucketOf` cut the port off the authority and nothing else looked at it. Both handlers now refuse a URL that names a port with exit 3 before connecting (ADR-2048); FitnessExt344Tests in each, and the built curl run end to end. `az` and `abfs` honour a URL port, so they do not have this. Commit: `fix(storage): BL-7704`.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 9ae3dc7a d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
