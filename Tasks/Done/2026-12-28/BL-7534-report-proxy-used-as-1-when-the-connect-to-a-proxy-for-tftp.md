---
id: BL-7534
title: Report proxy_used as 1 when the connect to a proxy for tftp fails
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ConnectionEndPointRecorder.ProxyConnect.cs, Transfer/Engine/Curl.Engine.UnitTests/ConnectionEndPointRecorderUsedProxyTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7534 — Report proxy_used as 1 when the connect to a proxy for tftp fails

## Goal

`%{proxy_used}` is `1` when the connect to a proxy for a `tftp://` URL fails, as in curl 8.24.0.

## Context

Found by session lane 6 on 2026-12-28 during BL-7406, measured with curl 8.24.0 on Linux: with `-x` naming a proxy that cannot be reached and a `tftp://` URL, curl prints `1` and Curl `0`. The other schemes measured agree. Where the value is lost was not looked into; `touches` is a first guess.

## Acceptance criteria

- [x] The case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in e3c8d3a4ea, session lane 6, 2026-12-28.
- Cause: `ConnectionEndPointRecorder.RecordProxyOf` did not count the HTTP proxy a `tftp` transfer asks for a UDP tunnel.
- Measured 2026-12-28 with curl 8.24.0 on Linux and Windows: `%{proxy_used}` is equal for `tftp://` through every kind of proxy, `-p`, `--preproxy`, `all_proxy` and `--noproxy`.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52304177131), before the last three rebases; the solution build and the tests of the changed areas passed on Windows after the second; the third brought nothing into the changed projects.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 6540bd9f d85d3d1d c271975f.
- 2026-12-28: Doing -> Done. CI run 52316868630 passed
