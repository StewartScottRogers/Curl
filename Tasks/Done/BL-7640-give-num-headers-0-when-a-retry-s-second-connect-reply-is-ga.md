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
completed: 2026-12-30
---
# BL-7640 — Give num_headers 0 when a retry's second CONNECT reply is garbage or has no headers

## Goal

`%{num_headers}` is 0, as curl 8.24.0 prints, when a retry's second CONNECT reply is `garbage` or a status line with no headers.

## Context

Measured in BL-7639: `--anyauth -u u:p -p -x <proxy> http://h/`, 401 with `Connection: close`, second CONNECT answered `garbage` gives curl 0 and Curl 5; `HTTP/1.1 403 F` with no headers under `-f` gives curl 0 (curl measured, Curl read from the code). With `--suppress-connect-headers` curl keeps 5, and `ConnectResult` does not tell the two apart (read from the code).

## Acceptance criteria

- [x] Unit tests pin `%{num_headers}` 0 for both replies and the earlier count for an empty and a suppressed reply.
## Notes

Session lane 3, 2026-12-30. Fixed in "fix(http): BL-7640 ...". No ADR.

Measured with curl 8.24.0 on Windows, the second CONNECT answered: `garbage\r\n\r\n` 0; a bare 403 (also under `-f`), bare 407, bare 200, a blank line and a status line alone 0; no reply, `garbage` or a status line with no line ending 4 (the 401's count in this exchange); under `--suppress-connect-headers` 4. So the rule is: once one line of the reply has ended, unless suppressed. Curl built here matches every case's `num_headers`; the one other difference, `http_code` on a bare 200 followed by silence, is BL-7645.

The cause: `HeaderCount` fell back on `FollowedHeaderCount` whenever the reply counted none. New `TransferReport.ConnectReplyReplacedFollowedHeaders` stops that; the Engine recorder clears it under `--suppress-connect-headers`. Outside `touches`: Protocol.Abstractions, Engine and its tests.

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 1923e83e.
- 2026-12-30: Doing -> Done. CI run 52756603134 passed
