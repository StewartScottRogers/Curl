---
id: BL-7689
title: Keep an HTTP/3 transfer through a MASQUE proxy alive when a cancelled tunnel read ends as an aborted IOException
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary, Wire/Quic/Curl.Quic.UnitTests, Extended/Features/Masque/Curl.Extension.Masque.UnitTests]
requirement: none
created: 2026-12-31
completed:
---
# BL-7689 — Keep an HTTP/3 transfer through a MASQUE proxy alive when a cancelled tunnel read ends as an aborted IOException

## Goal

An HTTP/3 transfer through a MASQUE proxy never fails with exit 56 because Windows ended a tunnel read the QUIC code itself cancelled as an aborted operation.

## Context

Reported by the Surly repository on v1.0.2, seen once on Windows and passing on retry (recipe masque-run-http3-through-a-masque-proxy-from-an-agent, case connect-ip): exit 56, `QUIC: the datagram channel failed: Unable to read data from the transport connection: The I/O operation has been aborted because of either a thread exit or an application request.`

The QUIC loop cancels its pending receive at every wake and timer. .NET normally ends such a read with `OperationCanceledException`, but when the cancel meets the read as it starts, a `NetworkStream` throws an `IOException` over `SocketError.OperationAborted`. `QuicConnection.IsAbortedRead` (BL-5565) knows only the bare `SocketException` of a UDP socket. `CapsuleDatagramChannel` (`-x`) unwraps the exception (BL-7598); the MASQUE tunnels hand it on as it is. `QuicClientConnector` knows neither form, so the same race fails a handshake.

## Acceptance criteria

- [ ] A `Curl.Quic.UnitTests` test whose fake channel ends a cancelled receive as an `IOException` over `SocketError.OperationAborted` keeps the connection usable, and fails without the fix.
- [ ] `Curl.Quic.UnitTests` tests pin that a handshake survives a receive aborted by its loss detection timer, its timeout and its caller's cancel, in both exception forms.
- [ ] An aborted read that the QUIC code did not cancel still fails the connection with exit 56.
- [ ] `dotnet build` and the fast tests are green.

## Notes

- Measured on Windows (.NET 10 loopback `NetworkStream`, 30 s of reads cancelled at random moments): 1,278,768 ended as `OperationCanceledException` and 585 as the `IOException` with exactly the reported text, each with its token cancelled. The socket read normally afterwards.
## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 324ae023 4f1909a7 a73b402a d265299d.
