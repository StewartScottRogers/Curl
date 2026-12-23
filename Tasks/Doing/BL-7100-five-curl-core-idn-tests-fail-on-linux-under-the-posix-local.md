---
id: BL-7100
title: Five Curl.Core IDN tests fail on Linux under the POSIX locale
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitTests]
requirement: none
created: 2026-12-22
completed:
---
# BL-7100 — Five Curl.Core IDN tests fail on Linux under the POSIX locale

## Goal

Curl.Core.UnitTests passes on Linux whatever the locale, or the locale dependence is documented where a test states it.

## Context

Measured on 2026-12-22 during BL-6996 in mcr.microsoft.com/dotnet/sdk:10.0: with no LANG set, TrySelect_PunycodeEntryForIdnHost_ConnectsDirectly, TrySelect_UnicodeEntryForIdnHost_StillUsesProxy and three FollowAsync_*LocationHost* tests fail; with LANG=C.UTF-8 and LC_ALL=C.UTF-8 all 2216 pass. Whether the product or the test should change was not looked at; measure real curl under the POSIX locale first.

## Acceptance criteria

- [ ] The five tests pass on Linux with LANG unset, or are pinned to the locale behaviour measured from curl.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 3874a45f.
