---
id: BL-7329
title: Make the pool test of a waiter whose opener fails pass on every run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/PoolingConnectorMultiplexingTests.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7329 — Make the pool test of a waiter whose opener fails pass on every run

## Goal

`PoolingConnectorMultiplexingTests.ConnectAsync_WaitingForAConnectThatFails_OpensItsOwn` passes on every run.

## Context

Seen by session lane 6 on 2026-12-24 in `mcr.microsoft.com/dotnet/sdk:10.0`: it failed in one of two full runs of `Curl.Networking.UnitTests`, then passed in 8 runs of its class alone.
The message was not kept, and the cause is not known: the test or the pool. The change under test then did not touch the pool.

## Acceptance criteria

- [ ] The cause is shown, and is in the test or, if a real transfer can meet it, fixed in the pool.
- [ ] The test passes 200 times in a row while other tests load the computer.
## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 0ecaa473 28cc1cf3.
