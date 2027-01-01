---
id: BL-7698
title: Keep the connection for reuse after a download is cancelled midway on macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine, Transfer/Networking]
requirement: none
created: 2027-01-01
completed:
---
# BL-7698 — Keep the connection for reuse after a download is cancelled midway on macOS

## Goal

After a cancelled download, the next request reports the connection behaviour curl would report, on every platform.

## Context

Reported by the Surly Cookbook Author on 2027-01-01 (message 20270101T074450Z), from Surly Documentation/Working/Flaky-Recipes.md. Recipe http-cancel-a-download-midway, macOS, Surly CI run 52204266596: after a cancelled download the next request reported no new connection (seen once).

## Acceptance criteria

- [ ] The Notes say how a cancelled transfer's connection could be offered to the next request, or what was ruled out.
- [ ] A platform-neutral unit test fails without the fix and passes with it, or the Notes say why no defect in Curl was found.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: eea3941d 6991e18e.
