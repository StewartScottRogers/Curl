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
completed: 2026-12-31
---
# BL-7691 — Check whether a cancelled TCP write on Windows ends as exit 55 instead of the time limit

## Goal

A write on a plaintext connection that its own token cancelled ends with `OperationCanceledException`, or it is shown that it already does.

## Context

Found in BL-7690, by reasoning only; nothing was measured. BL-7690 rewords a cancelled read that Windows ends as an `IOException` over `SocketError.OperationAborted`. `StreamConnection.WriteAsync` and `WriteWithoutBlockingAsync` were not looked at: if a cancelled write can end the same way, an upload stopped by `-m` would end as exit 55.

## Acceptance criteria

- [x] The task's Notes say whether a cancelled `NetworkStream` write on Windows was measured to end as that `IOException`.
- [x] If it was, a `StreamConnectionTests` test pins that such a write with its token cancelled throws `OperationCanceledException` carrying that token.

## Notes

Measured on Windows, yes. A temporary C# probe (not kept) raced a cancel against `NetworkStream.WriteAsync` on a loopback pair for 15 s per case. `IOException` over `SocketError.OperationAborted` with the token cancelled: 11 of 19,767 writes (4 MiB, peer reading), 26 of 201,988 (16 KiB, peer stalled), 28 of 27,100 (4 MiB, peer stalled), 0 of 306,569 (16 KiB, peer reading). Cause: `StreamConnection.WriteAsync` handed that exception on. `WriteWithoutBlockingAsync` sends on a socket without the token, so only its fallback for a stream with no socket goes through `WriteAsync`, which covers it. Exit 55 itself was not reproduced through the command line. Fixed by the commit `fix(networking): BL-7691` on work/dark-factory. No ADR: no behaviour choice, curl reports the time limit.
CI run 52985156390 then failed on Ubuntu: the two write tests did not pin `SendsAsSpaceFrees`, so on Linux the cancelled token ended the write before the failing stream was reached. Each now pins its path, and a test pins the Linux one. On Linux (Docker, sdk:10.0) Networking passed 8519 with 105 skipped, and 300 of 300 cancelled stalled writes on a real socket ended as a cancellation with the token.
Networking: 8584 passed, 39 skipped; gates 100/100, 0 failing; Console and Conformance unit tests passed in that run.

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: ff41e565 110c6062.
- 2026-12-31: Doing -> Done. CI run 52993470118 passed
