---
id: BL-7622
title: Answer a proxy's 407 on the next transfer after its reconnect failed, and keep the 401's -w values
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7622 — Answer a proxy's 407 on the next transfer after its reconnect failed, and keep the 401's -w values

## Goal

After a 401 or 407 with `Connection: close` whose reconnect fails, Curl's `-w` values and its next request are curl 8.24.0's.

## Context

Left over from BL-7614; the measurements are in its Notes.

1. Without `--retry`, curl's `-w` after the failed reconnect still reports the 401: `%{http_code}` 401, `%{num_headers}` 4, `%{size_header}` 136, `%{num_connects}` 1, `%{num_redirects}` 1. Curl reports `000` and zeros.
2. After a proxy's 407 with `Connection: close` and a refused reconnect, curl sends `Proxy-Authorization` (Digest or Basic) on the next transfer. Curl sends none.

## Acceptance criteria

- [ ] Both points are measured with curl 8.24.0 on Windows and Linux, and Curl's values and requests are the same.
- [ ] Kept credentials never go to another host or proxy than the one that asked; a unit test pins it.
- [ ] The BL-7591, BL-7596 and BL-7614 cases still match.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 10a46f60 4a4f52b7 7098c292 c271975f efc6e1b7.
