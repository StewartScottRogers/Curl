---
id: BL-7717
title: Fix fitness finding EXT-351: coap refuses -u instead of dropping it
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/Coap]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7717 — Fix fitness finding EXT-351: coap refuses -u instead of dropping it

## Goal

coap refuses an option it cannot act on.

## Context

Surly DockerServerTests/reports/Curl-Fitness-Review-2027-01-01T0811.md (commit c5ee4330f), reviewing v1.0.2, Windows only; it gives the repro and acceptance check. Read it with gh api repos/StewartScottRogers/Surly/contents/<path>.

## Acceptance criteria

- [x] A focused unit test fails without the fix and passes with it.
- [x] The finding's acceptance check in the report is met.

## Notes

Commit 1205af60ea, ADR-2056. Cause: nothing looked at the credentials. `-u`, netrc, URL credentials and `--oauth2-bearer` are now exit 4 before anything is opened. Measured on Windows against libcoap: the finding's repro is exit 4 with nothing on stdout; without `-u` the resource is served. `CoapCredentialRefusalTests`, which fail with the fix switched off. Other schemes: BL-7722.

GitHub run 53202877275 on the same code: tests passed on Windows, Linux and macOS and all four gates passed; its macOS audit self-tests and Curl.Mcp pack were still queued.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0fa67024 d3edcb24.
- 2027-01-01: Doing -> Done. CI run 53230970622 passed
