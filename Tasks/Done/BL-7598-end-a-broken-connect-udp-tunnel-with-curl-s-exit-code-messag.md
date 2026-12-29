---
id: BL-7598
title: End a broken CONNECT-UDP tunnel with curl's exit code, message and connect count
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Known-Upstream-Curl-Defects.md, Documentation/Planning/Decisions/ADR-1986-a-quic-failure-inside-a-connect-udp-tunnel-is-worded-by-itself.md, Documentation/Planning/Decisions/ADR-1987-connect-timeout-ends-a-silent-tunnel-handshake-as-the-connector-words-it.md, Documentation/Planning/Decisions/ADR-2039-a-broken-connect-udp-tunnel-ends-as-the-connect-it-is-part-of.md, Documentation/Planning/Decisions/README.md, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferDeadline.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpTransferDeadlineTunnelExpiryTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/MultiplexedConnectResult.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/MultiplexedConnectResultTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EndPointRecordingConnector.cs, Transfer/Engine/Curl.Engine.UnitTests/ConnectReplyHeaderCountingTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectTimeout.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Http2UdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyConnect.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/UdpTunnelBrokenException.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt166Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.UdpTunnelFailures.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.UdpTunnelProxyConnected.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.UdpTunnelReplyCounts.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorTests.Http2UdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpTunnelBrokenExceptionTests.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7598 — End a broken CONNECT-UDP tunnel with curl's exit code, message and connect count

## Goal

A CONNECT-UDP tunnel that breaks or stays silent ends as curl 8.24.0 ends it.

## Context

Measured against curl 8.24.0 by lane 3 in BL-7587; its Notes hold the cases.

1. `%{num_connects}` is 0 where curl gives 1, when no status line came.
2. A tunnel closed as soon as it opened gives exit 55 on Windows and 56 on Linux; curl gives 56 and 28.
3. A silent tunnel under `--connect-timeout` gives 55; curl gives 28.
4. A silent proxy under `--connect-timeout` says `Connection timeout`; curl says `Proxy CONNECT aborted due to timeout`.
5. CONNECT-UDP to an HTTP/2 proxy is not measured.

## Acceptance criteria

- [x] Points 1 to 4 give curl's exit code, message and `%{num_connects}` on Windows and Linux.
- [x] CONNECT-UDP to an HTTP/2 proxy is measured for a success, a refusal and a close, and matches or is named in Notes.
- [x] The BL-7587 cases still match.
- [x] Unit tests pin each fixed case, on its own platform where curl's answer differs.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 3 on 2026-12-29 in bdb5fc7a86, decided in ADR-2039 (it supersedes ADR-1987 and part of ADR-1986).

- Measured with curl 8.24.0 on Windows (official build) and Linux (`i81b4u/byo-curl:8.24.0-2026121601`), with `--http3-only -p -x` through loopback proxies over HTTP/1.1 and, with `--proxy-http2`, HTTP/2: 26 cases of a success, a refusal, a close, a reset and silence, under `-m`, `--connect-timeout`, `-f` and no option.
- Point 1: the connect says that the proxy was connected, and the engine counts it.
- Point 2: a failed read of the tunnel ends with 56 and the words of what failed. curl's 28 on Linux in BL-7587 came from Docker's relay, which turns a reset into a clean close; with the proxy beside curl a reset is 56 there too.
- Point 3: exit 28 with `Connection timed out after N milliseconds`. curl gave 55 in some Windows runs, when both of its timers ended in the same millisecond.
- Point 4: the awaited reply ends with the words of a CONNECT's.
- Point 5: a success, 403, 407, resets, GOAWAY and a silent proxy match on both platforms.
- Also fixed, found by repeating the good case: on Windows a read that the QUIC loop cancelled itself was at times taken for a broken tunnel, exit 56 in 1 of 72 working transfers. With the fix, 0 of 360.
- BL-7587's cases: equal to curl on Windows, and on Linux but for the clean close below.
- Files outside the first `touches` were added to it. GitHub's whole CI run 52543213261 passed, quality gates included, on the same change before a last rebase that brought only comments and documents.

Differences left:

- A tunnel the proxy closes cleanly (FIN or END_STREAM) ends at once with 56, where curl waits for a time limit: on purpose, in `Documentation/Known-Upstream-Curl-Defects.md`.
- A proxy that resets or closes at the moment of its reply gives timing-dependent words, and over HTTP/1.1 55 or 56, in curl too.
- Windows, HTTP/2 proxy that ends TLS without close_notify: worded as curl's Schannel build (ADR-1944); the official build says `Connection closed abruptly`.
- `--http3` (not `--http3-only`) through a proxy that breaks both tunnels: both fail, but Curl reports the TCP attempt's exit code (35), curl often the QUIC attempt's (56, 55 or 28), and `%{num_connects}` is 1 where curl counts both attempts, 2. Older than this task; not among its points.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ebda754e 4d643a2e 4ddba670 36831e26 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52565451078 passed
