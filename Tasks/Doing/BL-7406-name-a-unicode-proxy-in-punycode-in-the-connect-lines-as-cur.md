---
id: BL-7406
title: Name a Unicode proxy in Punycode in the connect lines as curl does under a UTF-8 locale
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking, Transfer/Core]
requirement: none
created: 2026-12-26
completed:
---
# BL-7406 — Name a Unicode proxy in Punycode in the connect lines as curl does under a UTF-8 locale

## Goal

Under a UTF-8 locale off Windows, `-v` and the connect failure name a Unicode proxy in Punycode, as curl 8.24.0 does.

## Context

Measured by session lane 2 on 2026-12-26 (BL-7387): curl 8.24.0 built from its release source on Debian, `LANG=C.UTF-8`, `-x http://bücher.example:18111`, writes `Failed to connect to xn--bcher-kva.example:18111 over proxy xn--bcher-kva.example` and resolves that name; Curl for linux-x64 writes `bücher.example` in both places. Seen in the same runs: Curl writes `connect to 127.0.0.1 port 18111 from 0.0.0.0 port 0 failed` where curl names the local address and port.

## Acceptance criteria

- [ ] Under a UTF-8 locale off Windows the `-v` lines and exit 7 message name the proxy as curl 8.24.0 does, pinned by a unit test.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: e95f0a4a.
