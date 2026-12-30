---
id: BL-7612
title: End a finished HTTP/3 transfer cleanly when its UDP tunnel breaks during the close
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-2039-a-broken-connect-udp-tunnel-ends-as-the-connect-it-is-part-of.md, Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/UdpTunnelBreak.cs, Transfer/Networking/Curl.Networking.UnitLibrary/UdpTunnelBrokenException.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt166Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpTunnelBreakTests.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpTunnelBrokenExceptionTests.cs, Wire/Http3/Curl.Http3.UnitLibrary/Http3ClientSession.cs, Wire/Http3/Curl.Http3.UnitTests/Http3ClientSessionTests.cs, Wire/Quic/Curl.Quic.UnitLibrary/Internals.md, Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnector.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Wire/Quic/Curl.Quic.UnitTests/QuicClientConnectorTests.cs, Wire/Quic/Curl.Quic.UnitTests/QuicConnectionTests.cs, Wire/Quic/Curl.Quic.UnitTests/QuicTestChannel.cs, Wire/Quic/Curl.Quic.UnitTests/QuicTestLiveChannel.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7612 — End a finished HTTP/3 transfer cleanly when its UDP tunnel breaks during the close

## Goal

A finished `--http3` transfer through a proxy tunnel keeps its result when the tunnel ends just as Curl closes.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. Since BL-7598 a failed tunnel write throws `UdpTunnelBrokenException`, a `SocketException`; it was an `IOException`. `Http3ClientSession.CloseAsync` ignores only `IOException`, so the exception leaves `DisposeAsync`, `Connection.DisposeAsync` is skipped, and the transfer may end with exit 2 (inferred).

## Acceptance criteria

- [x] A unit test whose channel fails the CONNECTION_CLOSE write with a `SocketException` reproduces it, then passes.
- [x] The connection is disposed on that path, and every other caller that closes a QUIC or HTTP/3 session is checked for the same narrow catch.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 3 on 2026-12-29 in 8b62e8fee5; ADR-2039 is brought up to date.

- Reproduced first: five new test cases failed before the fix, in the Quic, Http3 and Networking unit tests.
- Cause: `QuicConnection.CloseAsync` let the failed send of its CONNECTION_CLOSE escape to every caller. It is passed over there now, for a socket error and an `IOException`, and the channel is disposed. `Http3ClientSession.CloseAsync` takes both too.
- Other callers checked: DNS over QUIC (the EncryptedDns extension's and `DnsQuery`'s) and WebTransport had no catch at all and are covered by the fix in `QuicConnection`; a handshake given up at the connect limit (`QuicClientConnector`) sends its close the same way and stays exit 28.
- Second regression of BL-7598, in v1.0.0, found on the way: `coap://` and `dns://` through an HTTP/2 CONNECT-UDP proxy that resets the tunnel ended with exit 7 `Could not connect to server`, not 56. The extensions take any subclass of `SocketException` for a refused UDP port (`DatagramAddressWalk.IsPortUnreachable`). The channel throws exactly a `SocketException` again and keeps what failed in `CapsuleDatagramChannel.Break`. Measured with the native Windows build: 56 again, in the words from before BL-7598.
- BL-7598's 208 cases again on Windows and Linux: the same results, but for one whose timing varies in curl too. A working transfer through the tunnel: 240 of 240.
- GitHub's whole CI run 52612872878 passed, quality gates included. Rebases after it brought other lanes' fixes in files this task does not touch; the build and all fast tests passed again after the first, the build and six libraries' tests after the second, and the last brought task notes only.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 7d57c102 6c84888c c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52621378998 passed
