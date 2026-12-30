---
id: BL-7640
title: Give num_headers 0 when a retry's second CONNECT reply is garbage or has no headers
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-29
completed:
---
# BL-7640 — Give num_headers 0 when a retry's second CONNECT reply is garbage or has no headers

## Goal

`%{num_headers}` is 0, as curl 8.24.0 prints, when a retry's second CONNECT reply is `garbage` or a status line with no headers.

## Context

Measured in BL-7639: `--anyauth -u u:p -p -x <proxy> http://h/`, 401 with `Connection: close`, second CONNECT answered `garbage` gives curl 0 and Curl 5; `HTTP/1.1 403 F` with no headers under `-f` gives curl 0 (curl measured, Curl read from the code). With `--suppress-connect-headers` curl keeps 5, and `ConnectResult` does not tell the two apart (read from the code).

## Acceptance criteria

- [ ] Unit tests pin `%{num_headers}` 0 for both replies and the earlier count for an empty and a suppressed reply.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 1923e83e.
