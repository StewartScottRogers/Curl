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
completed: 2026-12-24
---
# BL-7318 — Word a control byte in a redirect's host or user as curl does, and leave redirect_url empty after a 101

## Goal

A redirect Curl refuses for its host or user reads as curl's, and `%{redirect_url}` after a 101 is as empty as curl's.

## Context

Measured by BL-7203 on 2026-12-24 with curl 8.24.0 on Windows: `Location: http://127.0.0.1<TAB>:P/a` with `-L` gives `Bad hostname`, `http://u<TAB>v@127.0.0.1:P/a` gives `Bad user` (both exit 3); Curl says `Malformed input to a URL function`. After `HTTP/1.1 101` with `Location: /never` then a 200, curl's `%{redirect_url}` is empty; Curl writes `http://127.0.0.1:P/never`.

## Acceptance criteria

- [x] Unit tests pin the two messages and the empty `%{redirect_url}`, measured with curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured with curl 8.24.0 (Windows), all with -L, exit 3 and an empty redirect_url: a control byte, DEL or space in the host gives "Bad hostname", in the user "Bad user", in the password "Bad password" (user, password, port, host are checked in that order), in the port the port reason; scheme-relative targets the same. After a 101 redirect_url is empty.
Fix: `RedirectFollower.ControlByteReason`, and `HttpRedirectLocation` keeps a scheme-relative value with a control byte in its authority as sent and returns none for a 101. Cgr061Tests now pins the measured words. Unit tests, Console and Conformance passed; gates of Curl.Core and Curl.Original.Protocol.Http: 100/100, 0 failing members. No ADR.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5e39bd20 c271975f.
- 2026-12-24: Doing -> Done. CI run 51707659930 passed
