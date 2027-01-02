---
id: BL-7696
title: Find the cause of exit 56 "QUIC: the datagram channel failed" in a MASQUE connect-ip run
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Wire/Quic]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7696 — Find the cause of exit 56 "QUIC: the datagram channel failed" in a MASQUE connect-ip run

## Goal

A MASQUE connect-ip transfer through an HTTP/3 proxy does not fail with exit 56 on a healthy loopback.

## Context

Reported by the Surly Cookbook Author on 2027-01-01 (message 20270101T074450Z), from Surly Documentation/Working/Flaky-Recipes.md. Recipe masque-run-http3-through-a-masque-proxy-from-an-agent, Windows, Surly CI run 52961194650, case connect-ip: exit 56 'QUIC: the datagram channel failed', seen once. BL-7689 to BL-7693 changed this area after v1.0.2.

## Acceptance criteria

- [x] The Notes say which code reports the message and what could make it fail there.
- [x] A unit test fails without the fix and passes with it, or the Notes say why no defect in Curl was found.

## Notes

- A real defect in v1.0.2, already fixed on this branch by BL-7689 (d07420c0a5), so no new product change. CI run 52961194650's log gives the whole message: `QUIC: the datagram channel failed: Unable to read data from the transport connection: The I/O operation has been aborted because of either a thread exit or an application request.` The run used `Surly.Curl.Mcp@1.0.2`.
- Reporting code: the catch-all of `QuicConnection.RunAsync`, which turns anything the loop throws into exit 56. Here it was the loop's own wake or timer cancelling the MASQUE tunnel's TCP read, which Windows ended as an `IOException` over `OperationAborted`; v1.0.2 knew only the bare `SocketException`. BL-7690 and BL-7691 also end such a TCP read or write as a cancellation at the connection. Otherwise the loop fails there when the proxy closes or resets the tunnel, or on an exception from the connection state.
- Proof: with the `IOException` clause of `AbortedChannelOperation.Is` removed, 3 of the 6 `*AbortsTheReceive*` tests fail (the three tunnel `IOException` rows); restored, they pass.
- No release holds the fix yet: none of the `v*` tags contains d07420c0a5. Surly sees it until it pins a later version.
- Not run: Surly's recipe itself.

Stopped 2027-01-01 at the factory's close. Its work is on master and tagged v1.0.3. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 53c1f109 b37c5107.
- 2027-01-01: Doing -> Done. CI run 53177861323 passed
