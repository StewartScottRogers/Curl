---
id: BL-7691
title: Check whether a cancelled TCP write on Windows ends as exit 55 instead of the time limit
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/StreamConnectionTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md]
requirement: none
created: 2026-12-31
completed:
---
# BL-7691 — Check whether a cancelled TCP write on Windows ends as exit 55 instead of the time limit

## Goal

A write on a plaintext connection that its own token cancelled ends with `OperationCanceledException`, or it is shown that it already does.

## Context

Found in BL-7690, by reasoning only; nothing was measured. BL-7690 rewords a cancelled read that Windows ends as an `IOException` over `SocketError.OperationAborted`. `StreamConnection.WriteAsync` and `WriteWithoutBlockingAsync` were not looked at: if a cancelled write can end the same way, an upload stopped by `-m` would end as exit 55.

## Acceptance criteria

- [ ] The task's Notes say whether a cancelled `NetworkStream` write on Windows was measured to end as that `IOException`.
- [ ] If it was, a `StreamConnectionTests` test pins that such a write with its token cancelled throws `OperationCanceledException` carrying that token.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: ff41e565 110c6062.
