---
id: BL-7638
title: Report -w values as curl does when the second CONNECT of an authentication retry fails
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-29
completed:
---
# BL-7638 — Report -w values as curl does when the second CONNECT of an authentication retry fails

## Goal

After an authentication retry whose second CONNECT fails, `-w` prints what curl 8.24.0 prints.

## Context

A review of BL-7622's `WithWhatIsLeftOf` (`HttpProtocolHandler.Connecting.cs`): `--anyauth -u u:p -x http://proxy https://host/`, the origin answers 401 with `Connection: close` and the proxy refuses the second CONNECT with 403. Curl keeps `http_code` 401 and drops the refused reply's bytes from `size_header`. STD-455 reports 000 for a redirect hop that fails in its CONNECT. Also check the kept proxy challenges in `HttpProtocolHandler.FirstAuthorization.cs` (answered for any scheme, a closed connection's NTLM Type 2 included).

## Acceptance criteria

- [ ] curl 8.24.0 is measured on the case, and the measurement is in Notes.
- [ ] Focused unit tests in `Curl.Original.Protocol.Http.UnitTests` pin `%{http_code}`, `%{size_header}` and `%{num_headers}` as measured when the second CONNECT fails.
- [ ] The kept-proxy-challenges note is fixed with a test, or filed as its own task.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 8ddcd523 32220889 05b8079a.
