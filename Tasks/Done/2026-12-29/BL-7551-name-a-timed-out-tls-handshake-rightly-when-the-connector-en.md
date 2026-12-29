---
id: BL-7551
title: Name a timed-out TLS handshake rightly when the connector ends late
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-2019-a-timed-out-connect-is-worded-from-the-phase-it-was-in.md, Documentation/Planning/Decisions/README.md, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerAltSvcVersionTests.cs, Hosts/Curl/Curl.Console.UnitTests/RecordingConnector.cs, Hosts/Curl/Curl.Console.UnitTests/ScriptedConnector.cs, Hosts/Curl/Curl.Console.UnitTests/ScriptedQuicConnector.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferDeadline.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Fakes/LateConnector.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Fakes/QueueConnector.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Fakes/StalledConnector.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpConnectLimitWordingTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpConnectTimedOutLineTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3ColdStart.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http3TcpFirstRace.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.LateConnect.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectPhase.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectPhaseProgress.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ConnectTarget.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ConnectPhaseProgressTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Dialing.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.SocksTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorConnectPhaseTests.cs]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7551 — Name a timed-out TLS handshake rightly when the connector ends late

## Goal

An `http` or `https` connect that a time limit ends gives the same text whether the cancelled connector ends at once or late, so `--connect-timeout` during a TLS handshake always says `Connection timed out after N milliseconds`, as curl 8.24.0 does.

## Context

Found by session lane 6 on 2026-12-28 from lane 2's red check, run 52342008795, Windows job: `ExecuteAsync_HandshakeOutlastsTheLimit_FailsWithExit28AndTheTimedOutAfterMillisecondsText (1000,null,1000)` got `Connection timeout after 1000 ms`.

- `HttpTransferDeadline.WhatTheEndedConnectLeftAsync` waits `ConnectorUnwindGrace`, 100 ms of real time, for the cancelled connect to end. When it ends later, the handler does not learn that the TCP connection was open, nor that a name was being resolved, nor the connection number, and uses the connect timeout's words with `#0`.
- The test took 3414 ms on that runner, so its threads were starved. The cause was read from the code and the log; it was not reproduced.
- The case has no `-m`. BL-7548, about `-m`'s two timers, does not settle it.
- The wait is short because a connector that never ends would hold the transfer that long past its limit (BL-5660).

## Acceptance criteria

- [x] A deterministic, platform-neutral unit test in `Curl.Original.Protocol.Http.UnitTests`, in which the connector ends later than 100 ms after its cancellation, fails before the fix and passes after it.
- [x] A connector that never ends still leaves the transfer ending at a bounded time, pinned by a test.
- [x] The changed library stays inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Done in 0d2fe433c6, session lane 6, 2026-12-28. Decision: ADR-2019.
- Cause: the http handler learned what a connect was waiting for only from the cancelled connector, and gave it 100 ms of real time to say so. A connector that answered later got a pending TCP connect's words. N, and which of two limits had passed, were read after that wait too.
- Fix: the connector tells `ConnectTarget.PhaseProgress` each phase as it enters it. The handler words the failure when the limit passes, from the limit that ran out first, the phase and the clock.
- The 100 ms wait stays, now on the transfer's `TimeProvider`, for what only the ended connect can give: its own timed-out result, the name lookup time and the connection number. A connector that never answers leaves lookup time unset and the connection number 0.
- Tests with a fake clock: `HttpConnectLimitWordingTests`, 13 cases. With the old `HttpTransferDeadline.cs` put back 12 of them fail, the handshake one with `Connection timeout after 1000 ms`. `TcpConnectorConnectPhaseTests` pins the phases.
- Found and fixed with it: an HTTPS proxy that never answers its ClientHello ended `--connect-timeout` with `Connection timeout after N ms` (read from the code). curl 8.24.0 (Schannel) says `Connection timed out after 1006 milliseconds`, measured 2026-12-28 on loopback; it is pinned.
- Other handlers: no other protocol handler under `Original` waits in real time. `MaxTimeWatchdog` in `Curl.Core` does, 3 s on the system's clock on purpose (ADR-1807). An attempt still stuck after those 3 s loses `Resolving timed out` for `Connection timed out`; left as it is. Under `Extended` only `ExtensionHelperProcessStarter` waits in real time, to drain a helper's stderr; it words no timeout.
- Checks: GitHub check run 52378990149 passed (Windows and Linux; macOS left out) on the tree before the last rebases. After rebasing over BL-7552 to BL-7557: solution build clean, 72346 fast tests in 118 projects and 20 Networking Integration tests passed. The full run before that one had one failure, ``DialAsync_ARefusedLoopbackConnect_NamesTheLocalAddressAndPort``, which this change does not touch; it then passed 4 of 4. It dials a port it has just freed, so another listener may have taken it (not proven). Gates: no member this change touched is outside them; the members listed in Networking, Http and Abstractions are in code it did not touch.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 07c516de 1222ab1d 8dcd0959.
- 2026-12-28: Doing -> Done. CI run 52395935894 passed
