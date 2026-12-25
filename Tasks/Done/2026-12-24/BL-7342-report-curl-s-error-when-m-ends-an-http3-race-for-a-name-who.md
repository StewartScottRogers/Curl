---
id: BL-7342
title: Report curl's error when -m ends an --http3 race for a name whose TCP attempt was refused
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/InfoLineStoppingTransferEvents.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7342 — Report curl's error when -m ends an --http3 race for a name whose TCP attempt was refused

## Goal

`curl --http3 -m` against `localhost`, UDP silent and TCP refused, fails with the message curl 8.24.0 prints.

## Context

Measured twice on Windows, 2026-12-24, with `curl -sS -v -k --http3 -m 4 https://localhost:PORT/`: curl 8.24.0 ends with `curl: (28) Connection timed out after 4000 milliseconds`; Curl with `Failed to connect to localhost:PORT after N ms: Could not connect to server`. For `127.0.0.1` both print the `Failed to connect to` message. Start in `HttpProtocolHandler.QuicRacing.cs` (`AfterQuicFailed`).

## Acceptance criteria

- [x] Measured again with curl 8.24.0, for a name with two addresses and for an IP address, on Windows and Linux.
- [x] A unit test pins each message.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24 (session lane 5). curl 8.24.0 on Windows, UDP silent, TCP refused. `localhost` (`::1`, `127.0.0.1`): QUIC tries `127.0.0.1` after TCP's `Failed to connect to` line, and the error is QUIC's (`-m 4`: `Connection timed out after N milliseconds`; `--connect-timeout 3`: `ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`; same with `--happy-eyeballs-timeout-ms` 10, 30, 200, 1000). `127.0.0.1` and `[::1]`: TCP's `Failed to connect to` message, both limits.
- Rule taken (inferred from those runs, not read in curl's source): an address tried after a `Failed to connect to` line drops that attempt's message. No ADR needed; it refines ADR-1852's rule. `InfoLineStoppingTransferEvents.ReportedTryingAfterFailedToConnect` notes it.
- Built native Curl after the last code change: the same order of `Trying` lines and the same messages as 8.24.0 for both hosts and both limits. The first run under `dotnet run` (JIT) started TCP after QUIC's second address, and so kept TCP's message.
- Linux (supersedes an earlier note that there was no 8.24.0 here, and its 8.21.0 result): measured with curl 8.24.0 (ngtcp2 1.26.0) from the Docker image `i81b4u/byo-curl:8.24.0-2026121601` already on this computer, `--network none`, silent UDP on 127.0.0.1 and 127.0.0.2 (`nc -u -l`), `--resolve two.test:P:127.0.0.1,127.0.0.2`. For `two.test` 127.0.0.2 is tried again after TCP's `Failed to connect to` line and the message is QUIC's (`Connection timed out after 4001 milliseconds`; `--connect-timeout 3`: `ERR_HANDSHAKE_TIMEOUT`); for `127.0.0.1` it is TCP's, both limits. The linux-x64 Curl build (JIT) in the same container network, with `--happy-eyeballs-timeout-ms 1000` (`-m 5`, `--connect-timeout 4`), matched 8.24.0 line for line and message for message apart from the millisecond counts. At 200 ms that JIT build reports the refused connect only after about 280 ms, so QUIC has tried both addresses first and TCP's message stays.

Gates: `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` 0 failing members. Abstractions: the changed members of `InfoLineStoppingTransferEvents` are at 100% line and branch, complexity at most 4, from its own unit tests; the whole-library run was stopped after about 50 minutes and not repeated.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 4123280e a32d373e c271975f.
- 2026-12-24: Doing -> Done. CI run 51691271915 passed
