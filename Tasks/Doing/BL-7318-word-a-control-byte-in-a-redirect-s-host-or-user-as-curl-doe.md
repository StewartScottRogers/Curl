---
id: BL-7318
title: Word a control byte in a redirect's host or user as curl does, and leave redirect_url empty after a 101
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7318 — Word a control byte in a redirect's host or user as curl does, and leave redirect_url empty after a 101

## Goal

A redirect Curl refuses for its host or user reads as curl's, and `%{redirect_url}` after a 101 is as empty as curl's.

## Context

Measured by BL-7203 on 2026-12-24 with curl 8.24.0 on Windows: `Location: http://127.0.0.1<TAB>:P/a` with `-L` gives `Bad hostname`, `http://u<TAB>v@127.0.0.1:P/a` gives `Bad user` (both exit 3); Curl says `Malformed input to a URL function`. After `HTTP/1.1 101` with `Location: /never` then a 200, curl's `%{redirect_url}` is empty; Curl writes `http://127.0.0.1:P/never`.

## Acceptance criteria

- [ ] Unit tests pin the two messages and the empty `%{redirect_url}`, measured with curl 8.24.0.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5e39bd20 c271975f.
