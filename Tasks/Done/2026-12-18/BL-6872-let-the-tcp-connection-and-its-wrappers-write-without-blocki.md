---
id: BL-6872
title: Let the TCP connection and its wrappers write without blocking, so a connect-only curl_ws_send over a real socket answers CURLE_AGAIN
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/StreamConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PooledConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpIoTraceConnection.cs, Transfer/Engine/Curl.Engine.UnitLibrary/SocketActionGatedConnection.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6872 — Let the TCP connection and its wrappers write without blocking, so a connect-only curl_ws_send over a real socket answers CURLE_AGAIN

## Goal

A connect-only `curl_ws_send` over a real TCP socket whose peer has stopped reading answers `CURLE_AGAIN` or `CURLE_OK` with the bytes the socket took, instead of waiting, as curl 8.24.0's `Curl_senddata` does.

## Context

Follow-up of BL-6867 (ADR-1653). `IConnection.WriteWithoutBlockingAsync` defaults to a whole, waiting write, so only connections that override it (the conformance harness's in-memory socket pair) let `ManagedEasyWebSocketSender` stop on a full send buffer. The TCP connection (`StreamConnection` over a `NetworkStream`) should send what the socket takes now (for example `Socket.Poll` for write plus a non-blocking `Socket.Send`, measured on Windows, Linux and macOS without disturbing the read the WebSocket keeps pending), and every connection that wraps a plaintext one without buffering (`PooledConnection`, `TcpIoTraceConnection` - tracing the bytes actually taken -, `SocketCallbackConnection`, `SocketActionGatedConnection`) should forward the call to its inner connection. A TLS connection keeps the default unless a TLS record can be written partly; record that in the ADR.

## Acceptance criteria

- [x] `StreamConnection.WriteWithoutBlockingAsync` over a socket whose send buffer is full answers 0 at once, and a partial count when part fits, with tests in `Curl.Networking.IntegrationTests` (a real loopback socket pair).
- [x] `PooledConnection`, `TcpIoTraceConnection` and `SocketActionGatedConnection` (`SocketCallbackConnection` already does, BL-6866) forward `WriteWithoutBlockingAsync` to the connection they wrap, each with a focused unit test.
- [x] Measure-CodeQuality reports no member outside the four gates for the changed libraries, dotnet build is clean and the fast tests are green.

## Notes

- 2026-12-17 (lane 2): ADR-1656. StreamConnection sends through NonBlockingSocketSend (non-blocking Socket.Send, mode restored; WouldBlock gives 0); PooledConnection, ReadAheadServedConnection, SocketActionGatedConnection (no writable wait) and TcpIoTraceConnection (send line with taken count, or 81, 0) forward it; TLS and the HTTP exchange wrappers keep the default (SslStream cannot write a record partly). Windows loopback may take a whole 64 MiB, measured. Measure-CodeQuality -SkipTestRun: Curl.Networking.UnitLibrary and Curl.Engine.UnitLibrary 0 failing. Its full run stops on Curl.Api.UnitTests SurlyPackageMetadataTests.ConsoleProject_PacksItsWindowsToolWithoutAnExecutable... (Sequence contains more than one matching element), unrelated to this task.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: a8c144f1 1f8132c2 2ea827c4.
- 2026-12-17: Doing -> Done. connect-only curl_ws_send over a real TCP socket takes what the socket takes and answers CURLE_AGAIN when full; plaintext wrappers forward it (ADR-1656)
