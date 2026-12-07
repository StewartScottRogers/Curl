---
id: BL-6536
title: Pace QUIC datagrams before they are numbered, so ACKs and RTT samples never wait behind a paced queue
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnectionState.cs, Wire/Quic/Curl.Quic.UnitTests]
requirement: none
created: 2026-12-07
completed:
---
# BL-6536 — Pace QUIC datagrams before they are numbered, so ACKs and RTT samples never wait behind a paced queue

## Goal

A 1-RTT packet gets its packet number, its send time and its ACK frame only when the pacer lets it go, so an acknowledgement never waits behind paced data and RTT samples never include time spent in the client's own queue.

## Context

Found by BL-6535. `QuicConnection.SendQueuedAsync` takes every datagram the congestion window allows from `QuicClientConnectionState.TakeDatagramsToSend` at once (each packet numbered, timed and counted in flight as it is built), then `SendAsync` paces them out one by one with `Task.Delay`, and the loop receives nothing until the queue is empty. With the 10-datagram bucket BL-6535 fixed, that queue grew to seconds: RTT samples included the queueing, packets still queued were declared lost and requeued, and the ACKs of the server's packets went out seconds late. A 100 MB upload to Kestrel/msquic then ended with exit 56 (ConnectionLost) after 57 to 84 s; the likely mechanism, not confirmed, is msquic's disconnect timeout (16 s without an acknowledgement of its packets). BL-6535's larger bucket keeps the queue short on loopback, but the structure still lets a slow path build it. Start in `QuicConnection.SendAsync` and `QuicClientConnectionState.TakeDatagramsToSend`: ask the pacer before building each datagram, and let the loop receive while it waits.

## Acceptance criteria

- [ ] A unit test with a `ManualTimerTimeProvider` shows that a datagram's packet is numbered and recorded as sent (`QuicLossRecovery.OnPacketSent`) at the time the pacer lets it go, not when an earlier burst was built.
- [ ] A unit test shows that a server datagram arriving while the pacer holds data is read and its ACK goes out in the next datagram sent.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: f8dd9168 311e3f0e efc6e1b7.
