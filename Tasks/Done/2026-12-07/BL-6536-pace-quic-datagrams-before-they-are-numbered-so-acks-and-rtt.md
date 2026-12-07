---
id: BL-6536
title: Pace QUIC datagrams before they are numbered, so ACKs and RTT samples never wait behind a paced queue
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnectionState.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnector.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicDatagramAssembler.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicPacer.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicPacketNumberSpace.cs, Wire/Quic/Curl.Quic.UnitLibrary/CLAUDE.md, Wire/Quic/Curl.Quic.UnitTests]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6536 — Pace QUIC datagrams before they are numbered, so ACKs and RTT samples never wait behind a paced queue

## Goal

A 1-RTT packet gets its packet number, its send time and its ACK frame only when the pacer lets it go, so an acknowledgement never waits behind paced data and RTT samples never include time spent in the client's own queue.

## Context

Found by BL-6535. `QuicConnection.SendQueuedAsync` takes every datagram the congestion window allows from `QuicClientConnectionState.TakeDatagramsToSend` at once (each packet numbered, timed and counted in flight as it is built), then `SendAsync` paces them out one by one with `Task.Delay`, and the loop receives nothing until the queue is empty. With the 10-datagram bucket BL-6535 fixed, that queue grew to seconds: RTT samples included the queueing, packets still queued were declared lost and requeued, and the ACKs of the server's packets went out seconds late. A 100 MB upload to Kestrel/msquic then ended with exit 56 (ConnectionLost) after 57 to 84 s; the likely mechanism, not confirmed, is msquic's disconnect timeout (16 s without an acknowledgement of its packets). BL-6535's larger bucket keeps the queue short on loopback, but the structure still lets a slow path build it. Start in `QuicConnection.SendAsync` and `QuicClientConnectionState.TakeDatagramsToSend`: ask the pacer before building each datagram, and let the loop receive while it waits.

## Acceptance criteria

- [x] A unit test with a `ManualTimerTimeProvider` shows that a datagram's packet is numbered and recorded as sent (`QuicLossRecovery.OnPacketSent`) at the time the pacer lets it go, not when an earlier burst was built.
- [x] A unit test shows that a server datagram arriving while the pacer holds data is read and its ACK goes out in the next datagram sent.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- **Cause.** Pacing happened after packets were built: `QuicClientConnectionState.Flush` numbered, timed and counted in flight every packet the congestion window allowed, and `QuicConnection.SendAsync` (and `QuicClientConnector.SendAsync`) then held each datagram with `Task.Delay` while the loop received nothing. A second, hidden half: `QuicDatagramAssembler` sent an ACK only when nothing else waited or the allowance had room, so an ACK due while data was held back went nowhere until the hold ended.
- **Fix.** Once the handshake is complete a flush builds only what both the window and the pacer allow: `QuicPacer.AvailableBytes` is the bucket's content, the allowance is the smaller of the two, and the in-flight bytes sent are taken out of the bucket at build time. When the pacer, not the window, stopped the flush with data left, `TimeUntilPacedSend` says when the bucket holds a full datagram again; `QuicConnection`'s loop waits for that beside the loss detection and idle timers while it keeps receiving, and its `SendAsync` no longer waits. A due ACK the allowance holds back now goes alone in a packet of its own (`QuicPacketNumberSpace.TakeAcknowledgement`, RFC 9002 section 7). The handshake is not paced (its few packets fit the 10-datagram bucket and the connector has no pacing timer). `TimeUntilSend(int)` and `OnDatagramSent(int)` left `QuicClientConnectionState`. Library `CLAUDE.md` updated; no ADR (RFC 9002 section 7.7 behaviour, no option or output change).
- **Tests.** `QuicPacedSendTests`: `TakeDatagramsToSend_PacerHoldsData_NumbersAndTimesItsPacketsWhenThePacerLetsThemGo` (no stream packet in flight while held; the 21 built at 1 ms all carry `TimeSent` 1 ms), `ServerPacketArrives_WhileThePacerHoldsData_IsReadAndItsAckGoesOutInTheNextDatagram` (clock frozen, a server PING is acknowledged while the 11520 stream bytes sent stay 11520) and `PacerTimer_DataHeld_WakesTheLoopToSendTheRest`; `QuicPacerTests.AvailableBytes_PartlySpentThenRefilled_IsWhatTheBucketHolds`. The old state test of `TimeUntilSend(int)` was removed with the method; `TakeDatagramsToSend_MoreDataThanTheWindow_...` now advances its clock a second so the window, not the pacer, limits it.
- **Verified.** `dotnet build Curl.slnx -warnaserror` clean; fast tests `Curl.Quic.UnitTests` 533 and `Curl.Http3.UnitTests` 366 green (one at a time); `Measure-CodeQuality.ps1 -Library Curl.Quic.UnitLibrary`: 100% line and branch, 0 failing members, worst CRAP 10.
- **Measured (Windows 11, Release curl.exe from this change, a throwaway Kestrel HTTP/3 server over msquic on loopback and a C# UDP loss proxy, neither committed).** 100 MB `--data-binary` upload direct, 4 of 4: exit 0, `len=104857600`, matching sha256, 5.6-7.2 s. Through the lossless proxy: exit 0, matching sha256, 5.7 s, largest client datagram 1200. Through the 3% loss proxy: exit 0, matching sha256, 10.9 s (BL-6535 measured 30.5 s). BL-6482 check, 20 MB download through the 3% proxy: 10 of 10 `[0 dl=20000000]` in 3.5-4.8 s, the last file's sha256 checked against the `i % 251` pattern; largest client datagram 1200.
- **Not measured.** Linux and macOS (no HTTP/3 server host here; CI runs the unit tests there); only the last download's sha256 was checked; no reference curl timing.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: f8dd9168 311e3f0e efc6e1b7.
- 2026-12-07: Doing -> Done. QUIC packets are now built when the pacer lets them go and ACKs never wait behind paced data; 100 MB upload 6 s, 3% loss download 10 of 10
