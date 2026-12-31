---
id: BL-7690
title: End a cancelled TCP read as a cancellation when Windows reports it as an aborted IOException
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/StreamConnectionTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md]
requirement: none
created: 2026-12-31
completed:
---
# BL-7690 — End a cancelled TCP read as a cancellation when Windows reports it as an aborted IOException

## Goal

A read of a plaintext connection that its own token cancelled always ends with `OperationCanceledException`, so a transfer stopped by a time limit reports the limit and not a receive failure.

## Context

Found in BL-7689. Measured there on Windows: 585 of 1,279,353 cancelled `NetworkStream` reads ended as an `IOException` over `SocketError.OperationAborted`, though their token was cancelled. `StreamConnection.ReadAsync` hands that exception on.

Read in the code, not measured in Curl: `TransferPerformer` and the protocol handlers catch only `OperationCanceledException` for `--max-time` and their other time limits, so a limit that meets a read as it starts would end as exit 56 and not 28. `SslStreamConnection.ReadAsync` could also reword the aborted read as a TLS failure. BL-7689 handled the QUIC users of a tunnel only.

## Acceptance criteria

- [ ] A `StreamConnectionTests` test pins that a read whose stream throws an `IOException` over `SocketError.OperationAborted` with its token cancelled throws `OperationCanceledException` carrying that token.
- [ ] A `StreamConnectionTests` test pins that the same exception without a cancelled token is thrown as it is.
- [ ] `dotnet build` and the fast tests are green.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 313adbb7 d53c36fc d265299d.
