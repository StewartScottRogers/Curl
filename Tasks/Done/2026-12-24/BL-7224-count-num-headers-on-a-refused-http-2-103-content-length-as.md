---
id: BL-7224
title: Count num_headers on a refused HTTP/2 103 content-length as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7224 — Count num_headers on a refused HTTP/2 103 content-length as curl does

## Goal

`%{num_headers}` matches curl 8.24.0 when an HTTP/2 `103` head is refused for carrying `content-length`.

## Context

Found during BL-7048 (ADR-1779). Measured with `Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2Frames "H :status: 103|content-length: 9","H! :status: 200"` (and `content-length: 0`), `-w "%{response_code} ... %{num_headers}"`: curl 8.24.0 reported `num_headers` 0 and `curl.exe` 1, the other counters equal. Measured with a `curl.exe` built before BL-7048's last edits, so confirm it first.

## Acceptance criteria

- [x] The two cases above give the same `%{num_headers}` through `curl.exe` as curl 8.24.0.
- [x] A focused unit test in `Curl.Original.Protocol.Http.UnitTests`, seen to fail first.

## Notes

Measured 2026-12-24 with curl 8.24.0 (`Record-CurlExchange.ps1`, `-w %{num_headers}`), over HTTP/2 prior knowledge and HTTP/1.1:
both cases of the task gave 0 in curl and 1 in Curl. The same cause showed in every failure after a bare 1xx head: curl counts
only the last head's lines, Curl fell back to an earlier head's (and counted the status line of a head cut before its empty line).
After the fix, 19 exchanges (the two cases, a 103 with a field, several 1xx heads, and fitness finding STD-148's) give the same
code, num_headers, size_header and exit code in both. STD-148's exchange now gives 0, where curl 8.22.0 gave 1 (ADR-1920).

The new tests were seen to fail against the unfixed `HttpProtocolHandler.TransferFailures.cs`.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b212f308 67101248.
- 2026-12-24: Doing -> Done. CI run 51641951798 passed
