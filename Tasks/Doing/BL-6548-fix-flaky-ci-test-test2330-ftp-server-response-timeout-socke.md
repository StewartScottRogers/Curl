---
id: BL-6548
title: Fix flaky CI test test2330 (FTP server response timeout, socket action API) on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches:
  - Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt
  - Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary
requirement: none
created: 2026-12-08
completed:
---
# BL-6548 — Fix flaky CI test test2330 (FTP server response timeout, socket action API) on Windows

## Goal

Upstream case test2330 (FTP server response timeout with the socket action API) passes every time on Windows CI, exiting 28 as curl does, never 1.

## Context

test2330 is on `PassingUpstreamCases.txt`. It failed once on the identical tree `fb62732806`:
- Failed in pull_request run 48064697561, job `Build and test (windows-latest)`, on 2026-12-08 at 13:03 UTC.
- Passed in push run 48004280212 on the same commit, and in every earlier run.

The failure message: `test2330 is on PassingUpstreamCases.txt and now fails: <verify><errorcode>: expected exit code 28, got 1`, after 32 s (`UpstreamConformanceTests.UpstreamCase_RunThroughCurl_HoldsTheRatchet`).

Exit 1 is unsupported protocol, or a generic failure on the multi socket-action path. That means the timeout path sometimes ends through a different error, probably a race between the server-response timer and the socket-action loop under a loaded CI runner. The commit holds only task files, so the change did not cause this.

Start with upstream `tests/data/test2330` at curl 8.23.0 and the multi socket-action FTP timeout path in Curl.

## Acceptance criteria

- [ ] The cause of the exit 1 is found and named in Notes, with the code path that returns 1 instead of 28.
- [ ] test2330 exits 28 in 50 back-to-back local runs of the upstream case on Windows, under CPU load (for example, with a parallel `dotnet build` running).
- [ ] A focused unit test in the fixed library's `.UnitTests` pins the timeout path to exit 28 (ADR-0482), using an injected `TimeProvider`, not wall-clock time.
- [ ] `dotnet build -warnaserror` is clean and the fast tests of the changed projects pass.

## Notes

## Log

- 2026-12-08: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: c1ee23f0 d6de1404 7b6f6d43 2beeba44.
