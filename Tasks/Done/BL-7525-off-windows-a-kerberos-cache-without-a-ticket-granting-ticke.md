---
id: BL-7525
title: Off Windows, a Kerberos cache without a ticket-granting ticket says Credential cache is empty as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7525 — Off Windows, a Kerberos cache without a ticket-granting ticket says Credential cache is empty as curl 8.24.0 does

## Goal

<!-- One sentence: the observable outcome once this task is done. -->

## Context

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [x] Off Windows, an empty cache, a cache holding only other tickets and one with an expired ticket-granting ticket write curl 8.24.0's `gss_init_sec_context()` lines, pinned in `HandBuiltSecurityContextFactoryTests.TicketGrantingTicketMessages.cs`.

## Notes
- 2026-12-28, session lane 2: fixed, ADR-2020. Crafted caches, no KDC: empty, other-service and expired-TGT `-v` lines identical to curl 8.24.0 on Linux.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
