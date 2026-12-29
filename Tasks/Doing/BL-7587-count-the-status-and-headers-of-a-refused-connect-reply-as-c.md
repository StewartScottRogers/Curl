---
id: BL-7587
title: Count the status and headers of a refused CONNECT reply as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-7588]
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-28
completed:
---
# BL-7587 — Count the status and headers of a refused CONNECT reply as curl does

## Goal

After a proxy's CONNECT or CONNECT-UDP reply fails, `%{http_connect}`, `%{size_header}` and `%{num_headers}` hold what curl gives.

## Context

Older differences measured in BL-7581 against curl 8.24.0 (its Notes have the details):

1. `Content-Length: x` in a refused reply: curl keeps the status and the count, Curl gives 000 and 0. Do BL-7588 first: until then, keeping the status would turn exit 8 into 22 with `-f`.
2. `%{num_headers}`: curl gives 0 with `--suppress-connect-headers`, counts the lines for `ftp` and `imap` (found in BL-7588), and counts a refused first line that holds a colon. Curl does none of the three.
3. CONNECT-UDP (`--http3-only` through a proxy): Curl leaves all three at 0 for a failed reply, and accepts a header line without a colon that curl refuses with exit 43.

## Acceptance criteria

- [ ] Each of the three points gives curl 8.24.0's values and exit code, measured with the same replies as BL-7581.
- [ ] Unit tests in the changed libraries pin each one.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: e34b9a5f fdb7d842 c271975f efc6e1b7.
